using Joignable.Domain.Enums;

namespace Joignable.Domain.Identity;

/// <summary>
/// Vérification d’identité d’un demandeur (JOI-030, JOI-031) : nom déclaré, pièce et selfie chiffrés sur le volume
/// dédié (clés de fichiers seulement en base), décision de la modération, date de suppression des fichiers.
/// </summary>
public sealed class IdentityCheck
{
    public const int NameMaxLength = 80;
    public static readonly TimeSpan Retention = TimeSpan.FromDays(365);

    private IdentityCheck()
    {
    }

    public Guid Id { get; private set; }

    public Guid UserId { get; private set; }

    public string FirstName { get; private set; } = string.Empty;

    public string LastName { get; private set; } = string.Empty;

    /// <summary>Clé du fichier chiffré de la pièce ; nulle après la purge.</summary>
    public string? DocumentBlobKey { get; private set; }

    public string? SelfieBlobKey { get; private set; }

    public IdentityCheckStatus Status { get; private set; }

    public DateTimeOffset SubmittedAt { get; private set; }

    public Guid? ReviewedBy { get; private set; }

    public DateTimeOffset? ReviewedAt { get; private set; }

    public string? RejectReason { get; private set; }

    /// <summary>Date de suppression des fichiers (un an après la dernière activité, à valider : JOI-007).</summary>
    public DateTimeOffset RetainUntil { get; private set; }

    public static IdentityCheck Submit(Guid id, Guid userId, string firstName, string lastName, string documentKey, string selfieKey, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(firstName);
        ArgumentException.ThrowIfNullOrWhiteSpace(lastName);
        ArgumentException.ThrowIfNullOrWhiteSpace(documentKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(selfieKey);
        return new IdentityCheck
        {
            Id = id,
            UserId = userId,
            FirstName = Trim(firstName),
            LastName = Trim(lastName),
            DocumentBlobKey = documentKey,
            SelfieBlobKey = selfieKey,
            Status = IdentityCheckStatus.Submitted,
            SubmittedAt = now,
            RetainUntil = now + Retention,
        };
    }

    public string FullName => $"{FirstName} {LastName}";

    public void Approve(Guid adminId, DateTimeOffset now) => Decide(IdentityCheckStatus.Approved, adminId, null, now);

    public void Reject(Guid adminId, string reason, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        Decide(IdentityCheckStatus.Rejected, adminId, reason.Trim(), now);
    }

    /// <summary>Activité du demandeur : la conservation repart pour un an.</summary>
    public void Touch(DateTimeOffset now) => RetainUntil = now + Retention;

    /// <summary>Fichiers supprimés (purge) : la décision reste.</summary>
    public void ForgetFiles()
    {
        DocumentBlobKey = null;
        SelfieBlobKey = null;
    }

    private void Decide(IdentityCheckStatus status, Guid adminId, string? reason, DateTimeOffset now)
    {
        if (Status != IdentityCheckStatus.Submitted)
        {
            throw new InvalidOperationException("Cette vérification a déjà été décidée.");
        }

        Status = status;
        ReviewedBy = adminId;
        ReviewedAt = now;
        RejectReason = reason;
    }

    private static string Trim(string value)
    {
        var trimmed = string.Join(' ', value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return trimmed.Length > NameMaxLength ? trimmed[..NameMaxLength] : trimmed;
    }
}
