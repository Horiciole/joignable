using Joignable.Application.Abstractions;
using Joignable.Application.Consents;
using Joignable.Application.Relations;
using Joignable.Domain.Audit;
using Joignable.Domain.Enums;
using Joignable.Domain.Profiles;

namespace Joignable.Application.Users;

/// <summary>Lecture du journal d’accès (JOI-026, JOI-037).</summary>
public interface IAccessLogQueries
{
    Task<List<AccessLogEntry>> ListForProfileAsync(Guid profileId, DateTimeOffset since, CancellationToken cancellationToken = default);

    Task<AccessLogEntry?> FindAsync(long id, CancellationToken cancellationToken = default);

    Task<List<AccessLogEntry>> ListForRequestAsync(Guid requestId, CancellationToken cancellationToken = default);
}

/// <summary>Export des données d’un titulaire (droit d’accès) : sans le numéro ni l’e-mail des proches.</summary>
public sealed record ProfileExport(
    DateTimeOffset ExportedAt,
    object Account,
    object Profile,
    IReadOnlyList<object> Relations,
    IReadOnlyList<object> Consents,
    IReadOnlyList<object> AccessLog);

/// <summary>Profil du titulaire : code public, préférences, export et suppression (JOI-020, JOI-026).</summary>
public sealed class ProfileService(
    IProfileRepository profiles,
    IUserRepository users,
    IRelationRepository relations,
    IConsentRepository consents,
    IAccessLogQueries accessLog,
    UserContacts contacts,
    ISecretGenerator generator,
    IUnitOfWork unitOfWork,
    IUserSessionInvalidator sessions,
    IClock clock)
{
    public Task<Profile?> FindAsync(Guid holderId, CancellationToken cancellationToken = default) =>
        profiles.FindByUserAsync(holderId, cancellationToken);

    /// <summary>Révocation du QR et du code (affaires perdues) : les anciens mènent à « introuvable ».</summary>
    public async Task<bool> RegeneratePublicIdentifiersAsync(Guid holderId, CancellationToken cancellationToken = default)
    {
        var profile = await profiles.FindByUserAsync(holderId, cancellationToken);
        if (profile is null)
        {
            return false;
        }

        profile.RegeneratePublicIdentifiers(generator.NewToken(128), generator.NewCode(Profile.ShortCodeLength));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task SetShowFirstNameAsync(Guid holderId, bool value, CancellationToken cancellationToken = default)
    {
        var profile = await profiles.FindByUserAsync(holderId, cancellationToken) ?? throw new InvalidOperationException("Profil introuvable.");
        profile.SetShowFirstName(value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task<ProfileExport?> ExportAsync(Guid holderId, CancellationToken cancellationToken = default)
    {
        var user = await users.FindByIdAsync(holderId, cancellationToken);
        var profile = await profiles.FindByUserAsync(holderId, cancellationToken);
        if (user is null || profile is null)
        {
            return null;
        }

        var relationList = await relations.ListActiveAsync(profile.Id, cancellationToken);
        var consentList = await consents.ListRecordsAsync(ConsentSubjectKind.Holder, holderId, cancellationToken);
        var log = await accessLog.ListForProfileAsync(profile.Id, DateTimeOffset.MinValue, cancellationToken);
        var names = relationList.ToDictionary(r => r.Id, r => $"{r.FirstName} {r.LastName}");

        return new ProfileExport(
            clock.UtcNow,
            new { phone = contacts.ReadPhone(user), email = contacts.ReadEmail(user), user.CreatedAt, user.PhoneVerifiedAt, user.EmailVerifiedAt, roles = user.Roles.Select(r => r.Role.ToString()) },
            new { profile.FirstName, profile.LastName, profile.City, code = profile.DisplayCode, profile.ShowFirstName, profile.CreatedAt },
            relationList.Select(r => (object)new { r.FirstName, r.LastName, kind = r.Kind.ToString(), r.Priority, mode = r.Mode.ToString(), status = r.Status.ToString(), r.ValidatedAt }).ToList(),
            consentList.Select(c => (object)new { c.DocumentId, c.AcceptedAt, proof = c.Proof.ToString() }).ToList(),
            log.Select(e => (object)new
            {
                e.At,
                action = e.Action.ToString(),
                contact = e.RelationId is { } id && names.TryGetValue(id, out var n) ? n : null,
                e.RequestId,
            }).ToList());
    }

    /// <summary>
    /// Suppression du profil (JOI-026) : suppression logique du profil, retrait de tous les proches (coordonnées
    /// effacées), rôle de titulaire retiré, toutes les sessions coupées. La purge définitive suit (JOI-044).
    /// </summary>
    public async Task<bool> DeleteAsync(Guid holderId, CancellationToken cancellationToken = default)
    {
        var user = await users.FindByIdAsync(holderId, cancellationToken);
        var profile = await profiles.FindByUserAsync(holderId, cancellationToken);
        if (user is null || profile is null)
        {
            return false;
        }

        var now = clock.UtcNow;
        foreach (var relation in await relations.ListActiveAsync(profile.Id, cancellationToken))
        {
            relation.Withdraw(now);
        }

        profile.Delete(now);
        user.RemoveRole(UserRole.Holder);
        user.RotateSecurityStamp();
        await unitOfWork.SaveChangesAsync(cancellationToken);
        sessions.Invalidate(holderId);
        return true;
    }
}
