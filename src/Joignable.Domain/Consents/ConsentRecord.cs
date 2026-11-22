using Joignable.Domain.Enums;

namespace Joignable.Domain.Consents;

/// <summary>Acceptation d’une version de document par un titulaire ou un proche. Jamais modifiée.</summary>
public sealed class ConsentRecord
{
    private ConsentRecord()
    {
    }

    public Guid Id { get; private set; }

    public ConsentSubjectKind SubjectKind { get; private set; }

    /// <summary>Identifiant de l’utilisateur ou de la relation, selon <see cref="SubjectKind"/>.</summary>
    public Guid SubjectId { get; private set; }

    public Guid DocumentId { get; private set; }

    public DateTimeOffset AcceptedAt { get; private set; }

    public ConsentProof Proof { get; private set; }

    public static ConsentRecord Accept(
        ConsentSubjectKind subjectKind, Guid subjectId, ConsentDocument document, ConsentProof proof, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(document);

        return new ConsentRecord
        {
            Id = Guid.CreateVersion7(now),
            SubjectKind = subjectKind,
            SubjectId = subjectId,
            DocumentId = document.Id,
            AcceptedAt = now,
            Proof = proof,
        };
    }
}
