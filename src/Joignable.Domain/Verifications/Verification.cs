using Joignable.Domain.Enums;

namespace Joignable.Domain.Verifications;

/// <summary>
/// Preuve de possession d’un numéro (spécifications §6). Seules les empreintes du numéro attendu
/// et du code sont stockées.
/// </summary>
public sealed class Verification
{
    /// <summary>Au-delà, la vérification échoue définitivement.</summary>
    public const int MaxAttempts = 5;

    private Verification()
    {
    }

    public Guid Id { get; private set; }

    public VerificationPurpose Purpose { get; private set; }

    /// <summary>Utilisateur ou relation concerné, selon <see cref="Purpose"/>.</summary>
    public Guid? SubjectId { get; private set; }

    public byte[] ExpectedPhoneHash { get; private set; } = [];

    public byte[] CodeHash { get; private set; } = [];

    public VerificationChannel Channel { get; private set; }

    public VerificationStatus Status { get; private set; }

    public int Attempts { get; private set; }

    /// <summary>Identifiant du message reçu ; unique en base, il rend le webhook idempotent.</summary>
    public string? ProviderMessageId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset ExpiresAt { get; private set; }

    public DateTimeOffset? VerifiedAt { get; private set; }

    /// <summary>
    /// Moment où l’effet a été utilisé par la page en attente (session ouverte) : une vérification
    /// réussie ne sert qu’une fois.
    /// </summary>
    public DateTimeOffset? ConsumedAt { get; private set; }

    public static Verification Create(
        VerificationPurpose purpose,
        Guid? subjectId,
        byte[] expectedPhoneHash,
        byte[] codeHash,
        VerificationChannel channel,
        DateTimeOffset now,
        TimeSpan lifetime)
    {
        ArgumentNullException.ThrowIfNull(expectedPhoneHash);
        ArgumentNullException.ThrowIfNull(codeHash);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(lifetime, TimeSpan.Zero);

        return new Verification
        {
            Id = Guid.CreateVersion7(now),
            Purpose = purpose,
            SubjectId = subjectId,
            ExpectedPhoneHash = expectedPhoneHash,
            CodeHash = codeHash,
            Channel = channel,
            Status = VerificationStatus.Pending,
            CreatedAt = now,
            ExpiresAt = now + lifetime,
        };
    }

    public bool IsOpenAt(DateTimeOffset now) => Status == VerificationStatus.Pending && now < ExpiresAt;

    /// <summary>Succès. Renvoie faux si la vérification n’était plus ouverte (rien n’est modifié).</summary>
    public bool TryVerify(string? providerMessageId, DateTimeOffset now)
    {
        if (!IsOpenAt(now))
        {
            ExpireIfDue(now);
            return false;
        }

        Status = VerificationStatus.Verified;
        VerifiedAt = now;
        ProviderMessageId = providerMessageId;
        return true;
    }

    /// <summary>Mauvais code depuis le bon numéro : un essai de plus, échec au cinquième.</summary>
    public void RegisterFailedAttempt(DateTimeOffset now)
    {
        if (!IsOpenAt(now))
        {
            ExpireIfDue(now);
            return;
        }

        Attempts++;
        if (Attempts >= MaxAttempts)
        {
            Status = VerificationStatus.Failed;
        }
    }

    /// <summary>
    /// Utilisation par la page en attente. Faux si la vérification n’a pas réussi, a déjà servi, ou a
    /// réussi depuis plus de <paramref name="maxAge"/>.
    /// </summary>
    public bool TryConsume(DateTimeOffset now, TimeSpan maxAge)
    {
        if (Status != VerificationStatus.Verified || ConsumedAt is not null || VerifiedAt is null || now - VerifiedAt > maxAge)
        {
            return false;
        }

        ConsumedAt = now;
        return true;
    }

    public void ExpireIfDue(DateTimeOffset now)
    {
        if (Status == VerificationStatus.Pending && now >= ExpiresAt)
        {
            Status = VerificationStatus.Expired;
        }
    }
}
