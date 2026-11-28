using Joignable.Application.Abstractions;
using Joignable.Application.Audit;
using Joignable.Application.Identity;
using Joignable.Application.Notifications;
using Joignable.Application.Relations;
using Joignable.Application.Users;
using Joignable.Domain.Access;
using Joignable.Domain.Enums;
using Joignable.Domain.Profiles;

namespace Joignable.Application.Access;

public interface IAccessRequestRepository
{
    void Add(AccessRequest request);

    Task<AccessRequest?> FindAsync(Guid id, CancellationToken cancellationToken = default);

    Task<int> CountSinceAsync(Guid requesterId, DateTimeOffset since, CancellationToken cancellationToken = default);

    Task<List<Guid>> DistinctProfilesSinceAsync(Guid requesterId, DateTimeOffset since, CancellationToken cancellationToken = default);

    void Add(ProfileSearch search);

    Task<int> CountSearchesSinceAsync(Guid requesterId, DateTimeOffset since, CancellationToken cancellationToken = default);

    Task<List<Profile>> FindProfilesAsync(string lastName, string firstName, string city, int take, CancellationToken cancellationToken = default);
}

/// <summary>Contact montré au demandeur : nom, lien, numéro (seule sortie d’un numéro en clair, après le journal).</summary>
public sealed record RevealedContact(string FirstName, string LastName, RelationKind Kind, string Phone);

/// <summary>Issue d’une demande : refus motivé, contact montré, ou demande relayée.</summary>
public sealed record AccessResult(AccessDecision Decision, AccessRequest? Request, string HolderName, RevealedContact? Contact = null, string? RelayedTo = null)
{
    public bool HasMoreContacts { get; init; }
}

/// <summary>
/// Demande d’accès (JOI-033) et révélation (JOI-034). Seul chemin vers un numéro de proche en clair : décision,
/// ligne <c>AccessLog</c> écrite dans une transaction, puis seulement le déchiffrement ; notification du titulaire.
/// </summary>
public sealed class AccessService(
    IAccessDecisionService decisions,
    IAccessRequestRepository requests,
    IProfileRepository profiles,
    IRelationRepository relations,
    IUserRepository users,
    IIdentityCheckRepository identities,
    IAccessLogQueries accessLog,
    IAuditLog audit,
    RelationContacts relationContacts,
    NotificationService notifications,
    IUnitOfWork unitOfWork,
    IClock clock)
{
    public const int MaxContactsPerRequest = 3;
    public static readonly QuotaLimits Limits = new();

    public async Task<Profile?> FindProfileAsync(string publicToken, CancellationToken cancellationToken = default) =>
        publicToken.Length is > 0 and <= 43 ? await profiles.FindByPublicTokenAsync(publicToken, cancellationToken) : null;

    public static string HolderName(Profile profile) => profile.ShowFirstName ? profile.FirstName : "ce titulaire";

    /// <summary>Nouvelle demande pour un profil : motif, déclaration, quotas, puis premier contact ou relais.</summary>
    public async Task<AccessResult?> RequestAsync(
        Guid requesterId, string publicToken, AccessReason? reason, string? reasonText, bool oath, string? ip, string? device,
        CancellationToken cancellationToken = default)
    {
        var profile = await FindProfileAsync(publicToken, cancellationToken);
        if (profile is null)
        {
            return null;
        }

        var now = clock.UtcNow;
        var requester = await users.FindByIdAsync(requesterId, cancellationToken) ?? throw new InvalidOperationException("Demandeur introuvable.");
        var identity = await identities.FindApprovedAsync(requesterId, cancellationToken);
        identity?.Touch(now);
        var recentProfiles = await requests.DistinctProfilesSinceAsync(requesterId, now.AddHours(-1), cancellationToken);
        var usage = new QuotaUsage(requester.CreatedAt, await requests.CountSinceAsync(requesterId, now.AddHours(-24), cancellationToken), recentProfiles.Count);
        var quotaExceeded = QuotaPolicy.WouldExceed(usage, Limits, now, isNewProfile: !recentProfiles.Contains(profile.Id));

        var context = new AccessContext
        {
            RequesterStatus = requester.Status,
            IdentityApproved = identity is not null,
            Reason = reason,
            ReasonText = reasonText,
            OathAccepted = oath,
            QuotaExceeded = quotaExceeded,
            ValidatedRelations = await CandidatesAsync(profile.Id, cancellationToken),
            MaxContactsPerRequest = MaxContactsPerRequest,
        };
        var decision = decisions.Decide(context);
        var holderName = HolderName(profile);

        // Une demande refusée pour motif invalide n’est pas enregistrée (le formulaire est simplement à corriger).
        if (decision is AccessDecision.Deny { Reason: DenyReason.InvalidRequest or DenyReason.IdentityRequired or DenyReason.AccountSuspended })
        {
            return new AccessResult(decision, null, holderName);
        }

        var request = AccessRequest.Create(requesterId, profile.Id, reason!.Value, reasonText, now);
        request.Record(decision);
        requests.Add(request);
        if (decision is AccessDecision.Deny { Reason: DenyReason.QuotaExceeded })
        {
            await AlertAdminsAsync($"Quota de demandes dépassé par {identity?.FullName ?? "un demandeur"}.", cancellationToken);
        }

        if (decision is AccessDecision.Deny)
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return new AccessResult(decision, request, holderName);
        }

        return await ExecuteAsync(decision, request, profile, identity!.FullName, AccessAction.RevealOne, ip, device, cancellationToken);
    }

    /// <summary>« Il ne répond pas » : contact suivant de la même demande, après confirmation, trois au plus.</summary>
    public async Task<AccessResult?> NextAsync(Guid requesterId, Guid requestId, bool didNotAnswer, string? ip, string? device, CancellationToken cancellationToken = default)
    {
        var request = await requests.FindAsync(requestId, cancellationToken);
        if (request is null || request.RequesterId != requesterId)
        {
            return null;
        }

        var profile = await profiles.FindAsync(request.ProfileId, cancellationToken);
        var requester = await users.FindByIdAsync(requesterId, cancellationToken);
        var identity = await identities.FindApprovedAsync(requesterId, cancellationToken);
        if (profile is null || requester is null)
        {
            return null;
        }

        var shown = (await accessLog.ListForRequestAsync(requestId, cancellationToken))
            .Where(e => e.RelationId is not null).Select(e => e.RelationId!.Value).Distinct().ToList();
        var decision = decisions.Decide(new AccessContext
        {
            RequesterStatus = requester.Status,
            IdentityApproved = identity is not null,
            Reason = request.Reason,
            ReasonText = request.ReasonText,
            OathAccepted = true,
            QuotaExceeded = false,
            ValidatedRelations = await CandidatesAsync(profile.Id, cancellationToken),
            AlreadyShown = shown,
            PreviousDidNotAnswer = didNotAnswer,
            MaxContactsPerRequest = MaxContactsPerRequest,
        });

        return decision is AccessDecision.Deny
            ? new AccessResult(decision, request, HolderName(profile))
            : await ExecuteAsync(decision, request, profile, identity!.FullName, AccessAction.RevealNext, ip, device, cancellationToken);
    }

    private async Task<AccessResult> ExecuteAsync(
        AccessDecision decision, AccessRequest request, Profile profile, string requesterName, AccessAction revealAction,
        string? ip, string? device, CancellationToken cancellationToken)
    {
        var relationId = decision switch
        {
            AccessDecision.RevealOne r => r.RelationId,
            AccessDecision.Relay r => r.RelationId,
            _ => throw new ArgumentOutOfRangeException(nameof(decision)),
        };
        var relation = await relations.FindAsync(relationId, cancellationToken) ?? throw new InvalidOperationException("Proche introuvable.");
        var isRelay = decision is AccessDecision.Relay;

        // 1. Journal et notifications dans une transaction : si quoi que ce soit échoue, rien n’est montré.
        await unitOfWork.InTransactionAsync(async ct =>
        {
            await unitOfWork.SaveChangesAsync(ct);
            await audit.AppendAccessAsync(new AccessLogRecord(request.Id, request.RequesterId, profile.Id, relation.Id, isRelay ? AccessAction.Relay : revealAction, ip, device), ct);
            await notifications.NotifyAsync(profile.UserId, NotificationKind.AccessOccurred,
                isRelay
                    ? $"{requesterName} a demandé à joindre {relation.FirstName} {relation.LastName} par l’application ({Reason(request)})."
                    : $"{requesterName} a vu le contact de {relation.FirstName} {relation.LastName} ({Reason(request)}).",
                "/journal", ct);
            if (isRelay && relation.UserId is { } relationAccount)
            {
                await notifications.NotifyAsync(relationAccount, NotificationKind.RelayRequested,
                    $"{requesterName}, dont l’identité est vérifiée, cherche à joindre {profile.FirstName} ({Reason(request)}). Rappelez si vous le souhaitez.",
                    $"/relais/{request.Id}", ct);
            }

            await unitOfWork.SaveChangesAsync(ct);
            return (true, true);
        }, cancellationToken);

        // 2. Seulement maintenant : déchiffrement (révélation directe).
        var candidates = await CandidatesAsync(profile.Id, cancellationToken);
        var shownCount = (await accessLog.ListForRequestAsync(request.Id, cancellationToken)).Select(e => e.RelationId).Distinct().Count();
        var hasMore = candidates.Count > shownCount && shownCount < MaxContactsPerRequest;
        return isRelay
            ? new AccessResult(decision, request, HolderName(profile), RelayedTo: relation.FirstName) { HasMoreContacts = hasMore }
            : new AccessResult(decision, request, HolderName(profile),
                new RevealedContact(relation.FirstName, relation.LastName, relation.Kind, relationContacts.ReadPhone(relation)!)) { HasMoreContacts = hasMore };
    }

    private async Task<List<RelationCandidate>> CandidatesAsync(Guid profileId, CancellationToken cancellationToken) =>
        (await relations.ListActiveAsync(profileId, cancellationToken))
            .Where(r => r.Status == RelationStatus.Validated)
            .Select(r => new RelationCandidate(r.Id, r.Priority, r.Mode))
            .ToList();

    private static string Reason(AccessRequest request) => request.Reason switch
    {
        AccessReason.Unreachable => "motif : personne injoignable",
        AccessReason.Medical => "motif : urgence médicale",
        AccessReason.Accident => "motif : accident",
        _ => "motif : autre",
    };

    private async Task AlertAdminsAsync(string message, CancellationToken cancellationToken)
    {
        foreach (var admin in await users.ListByRoleAsync(UserRole.SuperAdmin, cancellationToken))
        {
            await notifications.NotifyAsync(admin.Id, NotificationKind.ReportUpdated, message, "/admin", cancellationToken);
        }
    }
}

public enum SearchOutcome { Found, None, TooMany, Limit }

/// <summary>Recherche d’un profil par nom (JOI-032) : nom, prénom et ville exacts, trois résultats au plus.</summary>
public sealed class ProfileSearchService(IAccessRequestRepository requests, IUnitOfWork unitOfWork, IClock clock)
{
    public const int MaxResults = 3;
    public const int SearchesPerDay = 10;

    public async Task<(SearchOutcome Outcome, IReadOnlyList<Profile> Profiles)> SearchAsync(
        Guid requesterId, string? lastName, string? firstName, string? city, CancellationToken cancellationToken = default)
    {
        var now = clock.UtcNow;
        if (await requests.CountSearchesSinceAsync(requesterId, now.AddDays(-1), cancellationToken) >= SearchesPerDay)
        {
            return (SearchOutcome.Limit, []);
        }

        List<Profile> found = [];
        if (!string.IsNullOrWhiteSpace(lastName) && !string.IsNullOrWhiteSpace(firstName) && !string.IsNullOrWhiteSpace(city))
        {
            found = await requests.FindProfilesAsync(Profile.Normalize(lastName), Profile.Normalize(firstName), Profile.Normalize(city), MaxResults + 1, cancellationToken);
        }

        requests.Add(ProfileSearch.Create(requesterId, found.Count, now));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return found.Count switch
        {
            0 => (SearchOutcome.None, []),
            > MaxResults => (SearchOutcome.TooMany, []),
            _ => (SearchOutcome.Found, found),
        };
    }
}

/// <summary>Demande relayée vue par le proche (mode relais) : qui cherche à joindre, pourquoi, et comment le rappeler.</summary>
public sealed record RelayView(string RequesterName, string RequesterPhone, string HolderFirstName, AccessReason Reason, string? ReasonText, DateTimeOffset At);

public sealed class RelayService(
    IAccessRequestRepository requests, IAccessLogQueries accessLog, IRelationRepository relations, IProfileRepository profiles,
    IUserRepository users, UserContacts contacts, IIdentityCheckRepository identities)
{
    public async Task<RelayView?> FindAsync(Guid accountId, Guid requestId, CancellationToken cancellationToken = default)
    {
        var request = await requests.FindAsync(requestId, cancellationToken);
        if (request is null)
        {
            return null;
        }

        foreach (var entry in await accessLog.ListForRequestAsync(requestId, cancellationToken))
        {
            if (entry.Action == AccessAction.Relay && entry.RelationId is { } relationId
                && await relations.FindAsync(relationId, cancellationToken) is { UserId: var owner } relation && owner == accountId && relation.IsActive)
            {
                var requester = await users.FindByIdAsync(request.RequesterId, cancellationToken);
                var identity = await identities.FindApprovedAsync(request.RequesterId, cancellationToken);
                var profile = await profiles.FindAsync(request.ProfileId, cancellationToken);
                if (requester is null || identity is null || profile is null)
                {
                    return null;
                }

                return new RelayView(identity.FullName, contacts.ReadPhone(requester), profile.FirstName, request.Reason, request.ReasonText, entry.At);
            }
        }

        return null;
    }
}
