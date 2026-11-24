namespace Joignable.Domain.Users;

/// <summary>Code de secours du second facteur, à usage unique (spécifications §5). Seule l’empreinte est gardée.</summary>
public sealed class RecoveryCode
{
    private RecoveryCode()
    {
    }

    public Guid Id { get; private set; }

    public Guid UserId { get; private set; }

    public byte[] CodeHash { get; private set; } = [];

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? UsedAt { get; private set; }

    public static RecoveryCode Create(Guid userId, byte[] codeHash, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(codeHash);
        return new RecoveryCode { Id = Guid.CreateVersion7(now), UserId = userId, CodeHash = codeHash, CreatedAt = now };
    }

    public bool TryUse(DateTimeOffset now)
    {
        if (UsedAt is not null)
        {
            return false;
        }

        UsedAt = now;
        return true;
    }
}
