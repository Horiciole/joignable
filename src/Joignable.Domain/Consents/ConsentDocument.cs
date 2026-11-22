using Joignable.Domain.Enums;

namespace Joignable.Domain.Consents;

/// <summary>Version publiée d’un texte à accepter (CGU, confidentialité, consentement du proche).</summary>
public sealed class ConsentDocument
{
    private ConsentDocument()
    {
    }

    public Guid Id { get; private set; }

    public ConsentDocumentKind Kind { get; private set; }

    public int Version { get; private set; }

    public DateTimeOffset PublishedAt { get; private set; }

    /// <summary>SHA-256 du texte publié : prouve quel texte exact a été accepté.</summary>
    public byte[] ContentHash { get; private set; } = [];

    public static ConsentDocument Publish(ConsentDocumentKind kind, int version, byte[] contentHash, DateTimeOffset now)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(version, 1);
        ArgumentNullException.ThrowIfNull(contentHash);

        return new ConsentDocument
        {
            Id = Guid.CreateVersion7(now),
            Kind = kind,
            Version = version,
            PublishedAt = now,
            ContentHash = contentHash,
        };
    }
}
