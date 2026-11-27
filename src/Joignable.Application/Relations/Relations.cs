using Joignable.Application.Abstractions;
using Joignable.Application.Consents;
using Joignable.Application.Notifications;
using Joignable.Application.Users;
using Joignable.Application.Verifications;
using Joignable.Domain.Enums;
using Joignable.Domain.Profiles;
using Joignable.Domain.Relations;
using Joignable.Domain.Verifications;

namespace Joignable.Application.Relations;

public interface IRelationRepository
{
    void Add(Relation relation);

    Task<Relation?> FindAsync(Guid id, CancellationToken cancellationToken = default);

    Task<Relation?> FindByInviteTokenHashAsync(byte[] tokenHash, CancellationToken cancellationToken = default);

    /// <summary>Proches actifs (en attente ou validés) d’un profil, par priorité.</summary>
    Task<List<Relation>> ListActiveAsync(Guid profileId, CancellationToken cancellationToken = default);

    /// <summary>Proches dont le compte est celui-ci (relais, retrait depuis le compte).</summary>
    Task<List<Relation>> ListForAccountAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Ferme les liens d’invitation expirés des proches en attente ; renvoie leur nombre.</summary>
    Task<int> ExpireInvitesAsync(DateTimeOffset now, CancellationToken cancellationToken = default);
}

/// <summary>Seul endroit qui chiffre et déchiffre les coordonnées d’un proche.</summary>
public sealed class RelationContacts(IFieldEncryptor encryptor, ILookupHasher hasher)
{
    public (byte[] PhoneEnc, byte[] PhoneHash, byte[]? EmailEnc) Encrypt(Guid relationId, string phoneE164, string? email) =>
        (encryptor.Encrypt(phoneE164, relationId, nameof(Relation.PhoneEnc)),
         hasher.Hash(phoneE164),
         string.IsNullOrWhiteSpace(email) ? null : encryptor.Encrypt(EmailNormalizer.Normalize(email), relationId, nameof(Relation.EmailEnc)));

    public string? ReadPhone(Relation relation) =>
        relation.PhoneEnc is null ? null : encryptor.Decrypt(relation.PhoneEnc, relation.Id, nameof(Relation.PhoneEnc));

    public string? ReadEmail(Relation relation) =>
        relation.EmailEnc is null ? null : encryptor.Decrypt(relation.EmailEnc, relation.Id, nameof(Relation.EmailEnc));
}

public enum PriorityChoice { First, Second, Last }

public sealed record NewRelation(string FirstName, string LastName, string PhoneE164, string? Email, RelationKind Kind, PriorityChoice Priority);

public enum AddRelationError { None, NoProfile, OwnNumber, Duplicate, TooMany }

public sealed record AddRelationResult(AddRelationError Error, Relation? Relation = null, string? InviteToken = null);

/// <summary>Invitation vue par le proche sur <c>/i/{jeton}</c>.</summary>
public sealed record InvitationView(Relation Relation, Profile Profile, bool ProximityHasAccount);

/// <summary>
/// Proches d’un titulaire (JOI-023 à JOI-025) : ajout et invitation, ordre de priorité sans trou, validation par
/// le proche depuis son propre numéro, refus et retrait avec effacement immédiat des coordonnées.
/// </summary>
public sealed class RelationService(
    IRelationRepository relations,
    IProfileRepository profiles,
    IUserRepository users,
    RelationContacts relationContacts,
    VerificationService verifications,
    ISecretGenerator generator,
    ISecretHasher secretHasher,
    ILookupHasher lookupHasher,
    IUnitOfWork unitOfWork,
    IClock clock)
{
    public const int MaxRelations = 10;

    public async Task<(Profile? Profile, List<Relation> Relations)> ListAsync(Guid holderId, CancellationToken cancellationToken = default)
    {
        var profile = await profiles.FindByUserAsync(holderId, cancellationToken);
        return profile is null ? (null, []) : (profile, await relations.ListActiveAsync(profile.Id, cancellationToken));
    }

    /// <summary>Le proche du titulaire, ou <c>null</c> s’il n’existe pas ou appartient à un autre titulaire.</summary>
    public async Task<Relation?> FindOwnedAsync(Guid holderId, Guid relationId, CancellationToken cancellationToken = default)
    {
        var profile = await profiles.FindByUserAsync(holderId, cancellationToken);
        var relation = await relations.FindAsync(relationId, cancellationToken);
        return profile is not null && relation is not null && relation.ProfileId == profile.Id && relation.IsActive ? relation : null;
    }

    public async Task<AddRelationResult> AddAsync(Guid holderId, NewRelation input, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        var profile = await profiles.FindByUserAsync(holderId, cancellationToken);
        var holder = await users.FindByIdAsync(holderId, cancellationToken);
        if (profile is null || holder is null)
        {
            return new AddRelationResult(AddRelationError.NoProfile);
        }

        var phoneHash = lookupHasher.Hash(input.PhoneE164);
        if (holder.PhoneHash.AsSpan().SequenceEqual(phoneHash))
        {
            return new AddRelationResult(AddRelationError.OwnNumber);
        }

        var existing = await relations.ListActiveAsync(profile.Id, cancellationToken);
        if (existing.Any(r => r.PhoneHash is not null && r.PhoneHash.AsSpan().SequenceEqual(phoneHash)))
        {
            return new AddRelationResult(AddRelationError.Duplicate);
        }

        if (existing.Count >= MaxRelations)
        {
            return new AddRelationResult(AddRelationError.TooMany);
        }

        var now = clock.UtcNow;
        var id = Guid.CreateVersion7(now);
        var (phoneEnc, hash, emailEnc) = relationContacts.Encrypt(id, input.PhoneE164, input.Email);
        var position = input.Priority switch
        {
            PriorityChoice.First => 1,
            PriorityChoice.Second => Math.Min(2, existing.Count + 1),
            _ => existing.Count + 1,
        };
        var relation = Relation.Create(id, profile.Id, input.FirstName, input.LastName, phoneEnc, hash, emailEnc, input.Kind, position, now);
        var token = NewInvite(relation, now);

        existing.Insert(position - 1, relation);
        Renumber(existing);
        relations.Add(relation);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new AddRelationResult(AddRelationError.None, relation, token);
    }

    /// <summary>Nouveau lien d’invitation ; l’ancien ne marche plus.</summary>
    public async Task<string?> ResendInviteAsync(Guid holderId, Guid relationId, CancellationToken cancellationToken = default)
    {
        var relation = await FindOwnedAsync(holderId, relationId, cancellationToken);
        if (relation is null || relation.Status != RelationStatus.Pending)
        {
            return null;
        }

        var token = NewInvite(relation, clock.UtcNow);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return token;
    }

    /// <summary>Lien, priorité (1 = en premier) : l’ordre des autres est recalculé sans trou ni doublon.</summary>
    public async Task<bool> UpdateAsync(Guid holderId, Guid relationId, RelationKind kind, int priority, CancellationToken cancellationToken = default)
    {
        var relation = await FindOwnedAsync(holderId, relationId, cancellationToken);
        if (relation is null)
        {
            return false;
        }

        relation.ChangeKind(kind);
        var list = await relations.ListActiveAsync(relation.ProfileId, cancellationToken);
        list.Remove(relation);
        list.Insert(Math.Clamp(priority, 1, list.Count + 1) - 1, relation);
        Renumber(list);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<bool> WithdrawByHolderAsync(Guid holderId, Guid relationId, CancellationToken cancellationToken = default)
    {
        var relation = await FindOwnedAsync(holderId, relationId, cancellationToken);
        if (relation is null)
        {
            return false;
        }

        await EndAsync(relation, r => r.Withdraw(clock.UtcNow), cancellationToken);
        return true;
    }

    // ----- Côté proche : page /i/{jeton} -----

    public async Task<InvitationView?> FindInvitationAsync(string? token, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(token) || token.Length > 64)
        {
            return null;
        }

        var relation = await relations.FindByInviteTokenHashAsync(secretHasher.Hash(token), cancellationToken);
        if (relation is null || !relation.InviteUsableAt(clock.UtcNow))
        {
            return null;
        }

        var profile = await profiles.FindAsync(relation.ProfileId, cancellationToken);
        if (profile is null)
        {
            return null;
        }

        var phone = relationContacts.ReadPhone(relation)!;
        return new InvitationView(relation, profile, await users.FindByPhoneAsync(phone, cancellationToken) is not null);
    }

    /// <summary>
    /// Acceptation : mémorise le mode choisi et ouvre une vérification <c>Relation</c> attendue depuis le numéro
    /// déclaré. Le relais exige un compte à ce numéro. <c>null</c> si l’invitation n’est plus valable.
    /// </summary>
    public async Task<StartedVerification?> StartAcceptanceAsync(string token, RelationMode mode, CancellationToken cancellationToken = default)
    {
        var invitation = await FindInvitationAsync(token, cancellationToken);
        if (invitation is null)
        {
            return null;
        }

        var phone = relationContacts.ReadPhone(invitation.Relation)!;
        var account = await users.FindByPhoneAsync(phone, cancellationToken);
        if (mode == RelationMode.Relay && account is null)
        {
            return null;
        }

        invitation.Relation.RequestMode(mode, account?.Id);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await verifications.StartAsync(VerificationPurpose.Relation, invitation.Relation.Id, phone, cancellationToken);
    }

    public async Task<bool> RefuseAsync(string token, CancellationToken cancellationToken = default)
    {
        var invitation = await FindInvitationAsync(token, cancellationToken);
        if (invitation is null || invitation.Relation.Status != RelationStatus.Pending)
        {
            return false;
        }

        await EndAsync(invitation.Relation, r => r.Refuse(clock.UtcNow), cancellationToken);
        return true;
    }

    /// <summary>Retrait par le proche, depuis le lien de son invitation : sans justification, coordonnées effacées.</summary>
    public async Task<bool> WithdrawByTokenAsync(string token, CancellationToken cancellationToken = default)
    {
        var invitation = await FindInvitationAsync(token, cancellationToken);
        if (invitation is null)
        {
            return false;
        }

        await EndAsync(invitation.Relation, r => r.Withdraw(clock.UtcNow), cancellationToken);
        return true;
    }

    /// <summary>Retrait depuis le compte du proche (relais ou proche inscrit).</summary>
    public async Task<bool> WithdrawByAccountAsync(Guid accountId, Guid relationId, CancellationToken cancellationToken = default)
    {
        var relation = await relations.FindAsync(relationId, cancellationToken);
        if (relation is null || relation.UserId != accountId || !relation.IsActive)
        {
            return false;
        }

        await EndAsync(relation, r => r.Withdraw(clock.UtcNow), cancellationToken);
        return true;
    }

    private async Task EndAsync(Relation relation, Action<Relation> end, CancellationToken cancellationToken)
    {
        end(relation);
        var remaining = await relations.ListActiveAsync(relation.ProfileId, cancellationToken);
        remaining.Remove(relation);
        Renumber(remaining);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private string NewInvite(Relation relation, DateTimeOffset now)
    {
        var token = generator.NewToken(256);
        relation.RenewInvite(secretHasher.Hash(token), now);
        return token;
    }

    private static void Renumber(List<Relation> ordered)
    {
        for (var i = 0; i < ordered.Count; i++)
        {
            ordered[i].SetPriority(i + 1);
        }
    }
}

/// <summary>
/// Effet d’une vérification <c>Relation</c> réussie (spécifications §6) : le proche est validé dans le mode
/// choisi, son consentement est enregistré avec la preuve, le titulaire est prévenu.
/// </summary>
public sealed class RelationVerificationEffect(
    IRelationRepository relations,
    IProfileRepository profiles,
    IConsentRepository consents,
    NotificationService notifications,
    IClock clock) : IVerificationEffect
{
    public VerificationPurpose Purpose => VerificationPurpose.Relation;

    public async Task ApplyAsync(Verification verification, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(verification);
        if (verification.SubjectId is not { } relationId
            || await relations.FindAsync(relationId, cancellationToken) is not { } relation)
        {
            return;
        }

        var now = clock.UtcNow;
        if (!relation.Validate(verification.Channel, now))
        {
            return;
        }

        var document = await consents.FindLatestAsync(ConsentDocumentKind.RelationConsent, cancellationToken);
        if (document is not null)
        {
            consents.Add(Domain.Consents.ConsentRecord.Accept(
                ConsentSubjectKind.Relation, relation.Id, document,
                verification.Channel == VerificationChannel.Sms ? ConsentProof.Sms : ConsentProof.WhatsApp, now));
        }

        if (await profiles.FindAsync(relation.ProfileId, cancellationToken) is { } profile)
        {
            await notifications.NotifyAsync(
                profile.UserId, NotificationKind.RelationValidated,
                $"{relation.FirstName} {relation.LastName} a accepté d’être votre contact ({(relation.Mode == RelationMode.Relay ? "par l’application" : "accès direct")}).",
                "/profil", cancellationToken);
        }
    }
}
