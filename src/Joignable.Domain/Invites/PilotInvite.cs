namespace Joignable.Domain.Invites;

/// <summary>Code d’invitation du pilote fermé (spécifications §11). Seule l’empreinte du code est gardée.</summary>
public sealed class PilotInvite
{
    private PilotInvite()
    {
    }

    public Guid Id { get; private set; }

    public byte[] CodeHash { get; private set; } = [];

    /// <summary>Super administrateur qui a généré le code ; nul s’il a été créé hors application.</summary>
    public Guid? CreatedBy { get; private set; }

    public Guid? UsedByUserId { get; private set; }

    public DateTimeOffset? UsedAt { get; private set; }

    public DateTimeOffset ExpiresAt { get; private set; }

    public static PilotInvite Create(byte[] codeHash, Guid? createdBy, DateTimeOffset expiresAt, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(codeHash);
        if (expiresAt <= now)
        {
            throw new ArgumentOutOfRangeException(nameof(expiresAt), "L’expiration doit être dans le futur.");
        }

        return new PilotInvite
        {
            Id = Guid.CreateVersion7(now),
            CodeHash = codeHash,
            CreatedBy = createdBy,
            ExpiresAt = expiresAt,
        };
    }

    public bool IsUsableAt(DateTimeOffset now) => UsedAt is null && now < ExpiresAt;

    /// <summary>Consomme le code. Renvoie faux s’il est déjà utilisé ou expiré.</summary>
    public bool TryUse(Guid userId, DateTimeOffset now)
    {
        if (!IsUsableAt(now))
        {
            return false;
        }

        UsedByUserId = userId;
        UsedAt = now;
        return true;
    }
}
