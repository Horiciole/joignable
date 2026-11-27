namespace Joignable.Domain.Users;

/// <summary>
/// Lien de vérification d’une adresse e-mail (JOI-015) : jeton de 256 bits gardé en empreinte, 24 heures, usage
/// unique. L’adresse visée est chiffrée ici : l’adresse vérifiée en place reste active jusqu’au clic.
/// </summary>
public sealed class EmailVerification
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromHours(24);

    private EmailVerification()
    {
    }

    public Guid Id { get; private set; }

    public Guid UserId { get; private set; }

    public byte[] EmailEnc { get; private set; } = [];

    public byte[] EmailHash { get; private set; } = [];

    public byte[] TokenHash { get; private set; } = [];

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset ExpiresAt { get; private set; }

    public DateTimeOffset? UsedAt { get; private set; }

    public static EmailVerification Create(Guid id, Guid userId, byte[] emailEnc, byte[] emailHash, byte[] tokenHash, DateTimeOffset now) =>
        new() { Id = id, UserId = userId, EmailEnc = emailEnc, EmailHash = emailHash, TokenHash = tokenHash, CreatedAt = now, ExpiresAt = now + Lifetime };

    public bool TryUse(DateTimeOffset now)
    {
        if (UsedAt is not null || now >= ExpiresAt)
        {
            return false;
        }

        UsedAt = now;
        return true;
    }
}
