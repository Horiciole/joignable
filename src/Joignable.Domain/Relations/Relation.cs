using Joignable.Domain.Enums;

namespace Joignable.Domain.Relations;

/// <summary>
/// Proche déclaré par un titulaire (spécifications §4). N’existe pour les demandeurs qu’une fois validé par
/// le proche lui-même, depuis son propre numéro. Au retrait ou au refus, les coordonnées sont effacées.
/// </summary>
public sealed class Relation
{
    public const int NameMaxLength = 80;
    public static readonly TimeSpan InviteLifetime = TimeSpan.FromDays(7);

    private Relation()
    {
    }

    public Guid Id { get; private set; }

    public Guid ProfileId { get; private set; }

    /// <summary>Compte du proche, s’il en a un (exigé pour le mode relais).</summary>
    public Guid? UserId { get; private set; }

    public string FirstName { get; private set; } = string.Empty;

    public string LastName { get; private set; } = string.Empty;

    /// <summary>Numéro chiffré ; vide après un retrait ou un refus.</summary>
    public byte[]? PhoneEnc { get; private set; }

    /// <summary>Empreinte du numéro ; vide après un retrait ou un refus.</summary>
    public byte[]? PhoneHash { get; private set; }

    public byte[]? EmailEnc { get; private set; }

    public RelationKind Kind { get; private set; }

    /// <summary>1 = contacté en premier. Sans trou ni doublon parmi les proches actifs d’un profil.</summary>
    public int Priority { get; private set; }

    public RelationMode Mode { get; private set; }

    /// <summary>Mode choisi par le proche sur la page d’invitation, appliqué à la validation.</summary>
    public RelationMode? RequestedMode { get; private set; }

    public RelationStatus Status { get; private set; }

    /// <summary>Empreinte du jeton du lien <c>/i/{jeton}</c> (256 bits).</summary>
    public byte[]? InviteTokenHash { get; private set; }

    public DateTimeOffset? InviteExpiresAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? ValidatedAt { get; private set; }

    public VerificationChannel? ValidatedVia { get; private set; }

    public DateTimeOffset? EndedAt { get; private set; }

    public bool IsActive => Status is RelationStatus.Pending or RelationStatus.Validated;

    public static Relation Create(
        Guid id, Guid profileId, string firstName, string lastName, byte[] phoneEnc, byte[] phoneHash, byte[]? emailEnc,
        RelationKind kind, int priority, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(phoneEnc);
        ArgumentNullException.ThrowIfNull(phoneHash);
        var relation = new Relation
        {
            Id = id,
            ProfileId = profileId,
            PhoneEnc = phoneEnc,
            PhoneHash = phoneHash,
            EmailEnc = emailEnc,
            Kind = kind,
            Priority = priority,
            Mode = RelationMode.Direct,
            Status = RelationStatus.Pending,
            CreatedAt = now,
        };
        relation.Rename(firstName, lastName);
        return relation;
    }

    public void Rename(string firstName, string lastName)
    {
        FirstName = Clean(firstName, nameof(firstName));
        LastName = Clean(lastName, nameof(lastName));
    }

    public void ChangeKind(RelationKind kind) => Kind = kind;

    /// <summary>Rechiffrement avec la clé courante (rotation) : mêmes valeurs en clair.</summary>
    public void ReplaceCiphertexts(byte[] phoneEnc, byte[]? emailEnc)
    {
        ArgumentNullException.ThrowIfNull(phoneEnc);
        PhoneEnc = phoneEnc;
        EmailEnc = emailEnc;
    }

    public void SetPriority(int priority)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(priority, 1);
        Priority = priority;
    }

    /// <summary>Nouveau lien d’invitation (le précédent cesse de marcher), valable 7 jours.</summary>
    public void RenewInvite(byte[] tokenHash, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(tokenHash);
        EnsureActive();
        InviteTokenHash = tokenHash;
        InviteExpiresAt = now + InviteLifetime;
    }

    /// <summary>Le lien sert à accepter tant qu’il n’a pas expiré, puis, une fois validé, à se retirer.</summary>
    public bool InviteUsableAt(DateTimeOffset now) =>
        IsActive && InviteTokenHash is not null && (Status == RelationStatus.Validated || now < InviteExpiresAt);

    public void ExpireInviteIfDue(DateTimeOffset now)
    {
        if (Status == RelationStatus.Pending && InviteExpiresAt <= now)
        {
            InviteTokenHash = null;
        }
    }

    /// <summary>Choix du proche avant la preuve WhatsApp ; le relais exige un compte.</summary>
    public void RequestMode(RelationMode mode, Guid? accountId)
    {
        EnsureActive();
        if (mode == RelationMode.Relay && accountId is null)
        {
            throw new InvalidOperationException("Le mode relais exige un compte Joignable.");
        }

        RequestedMode = mode;
        UserId = accountId ?? UserId;
    }

    /// <summary>Validation par le proche, prouvée depuis son numéro. Renvoie faux si la relation n’est plus active.</summary>
    public bool Validate(VerificationChannel via, DateTimeOffset now)
    {
        if (!IsActive)
        {
            return false;
        }

        Mode = RequestedMode ?? RelationMode.Direct;
        RequestedMode = null;
        Status = RelationStatus.Validated;
        ValidatedAt ??= now;
        ValidatedVia = via;
        return true;
    }

    public void Refuse(DateTimeOffset now) => End(RelationStatus.Refused, now);

    /// <summary>Retrait (par le titulaire ou le proche) : coordonnées effacées immédiatement.</summary>
    public void Withdraw(DateTimeOffset now) => End(RelationStatus.Withdrawn, now);

    private void End(RelationStatus status, DateTimeOffset now)
    {
        if (!IsActive)
        {
            return;
        }

        Status = status;
        EndedAt = now;
        PhoneEnc = null;
        PhoneHash = null;
        EmailEnc = null;
        InviteTokenHash = null;
        RequestedMode = null;
        Priority = 0;
    }

    private void EnsureActive()
    {
        if (!IsActive)
        {
            throw new InvalidOperationException("Ce proche a été retiré ou a refusé.");
        }
    }

    private static string Clean(string value, string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, name);
        var trimmed = string.Join(' ', value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return trimmed.Length > NameMaxLength ? throw new ArgumentException($"{name} : {NameMaxLength} caractères au plus.", name) : trimmed;
    }
}
