using Joignable.Application.Abstractions;
using Joignable.Domain.Consents;
using Joignable.Domain.Enums;

namespace Joignable.Application.Consents;

public enum ConsentOutcome
{
    Recorded,

    /// <summary>La version affichée n’est plus la dernière : le texte doit être relu.</summary>
    OutdatedVersion,
}

/// <summary>
/// Versions publiées des textes et acceptations (spécifications §4). Une acceptation est liée à la
/// version exacte affichée au moment du clic.
/// </summary>
public sealed class ConsentService(IConsentRepository consents, IUnitOfWork unitOfWork, IClock clock)
{
    /// <summary>Textes que tout titulaire et tout demandeur doivent avoir acceptés dans leur dernière version.</summary>
    public static readonly IReadOnlyList<ConsentDocumentKind> AccountDocuments = [ConsentDocumentKind.Terms, ConsentDocumentKind.Privacy];

    /// <summary>
    /// Enregistre la version d’un texte au démarrage. Si elle existe déjà avec une autre empreinte, le texte
    /// a changé sans changer de version : on refuse, sans quoi une acceptation passée ne prouverait plus rien.
    /// </summary>
    public async Task EnsurePublishedAsync(
        ConsentDocumentKind kind, int version, byte[] contentHash, DateTimeOffset publishedAt, CancellationToken cancellationToken = default)
    {
        var existing = await consents.FindAsync(kind, version, cancellationToken);
        if (existing is null)
        {
            consents.Add(ConsentDocument.Publish(kind, version, contentHash, publishedAt));
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return;
        }

        if (!existing.ContentHash.AsSpan().SequenceEqual(contentHash))
        {
            throw new InvalidOperationException(
                $"Le texte {kind} version {version} a changé depuis sa publication. Augmentez sa version au lieu de modifier une version publiée.");
        }
    }

    /// <summary>
    /// Ajoute l’acceptation de la version <paramref name="displayedVersion"/> (sans enregistrer : elle part avec
    /// l’unité de travail de l’appelant). Refusée si ce n’est plus la dernière version publiée.
    /// </summary>
    public async Task<ConsentOutcome> AcceptAsync(
        ConsentSubjectKind subjectKind, Guid subjectId, ConsentDocumentKind kind, int displayedVersion, ConsentProof proof,
        CancellationToken cancellationToken = default)
    {
        var latest = await consents.FindLatestAsync(kind, cancellationToken)
            ?? throw new InvalidOperationException($"Aucune version publiée de {kind}.");
        if (latest.Version != displayedVersion)
        {
            return ConsentOutcome.OutdatedVersion;
        }

        consents.Add(ConsentRecord.Accept(subjectKind, subjectId, latest, proof, clock.UtcNow));
        return ConsentOutcome.Recorded;
    }

    /// <summary>Textes du compte dont la dernière version n’a pas été acceptée par ce titulaire ou demandeur.</summary>
    public async Task<IReadOnlyList<ConsentDocumentKind>> MissingAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var accepted = (await consents.ListRecordsAsync(ConsentSubjectKind.Holder, userId, cancellationToken))
            .Select(r => r.DocumentId)
            .ToHashSet();
        var missing = new List<ConsentDocumentKind>();
        foreach (var kind in AccountDocuments)
        {
            var latest = await consents.FindLatestAsync(kind, cancellationToken);
            if (latest is not null && !accepted.Contains(latest.Id))
            {
                missing.Add(kind);
            }
        }

        return missing;
    }
}
