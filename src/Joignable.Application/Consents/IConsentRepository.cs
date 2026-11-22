using Joignable.Domain.Consents;
using Joignable.Domain.Enums;

namespace Joignable.Application.Consents;

public interface IConsentRepository
{
    /// <summary>Version la plus récente publiée d’un type de document, ou nulle s’il n’y en a aucune.</summary>
    Task<ConsentDocument?> FindLatestAsync(ConsentDocumentKind kind, CancellationToken cancellationToken = default);

    Task<ConsentDocument?> FindAsync(ConsentDocumentKind kind, int version, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ConsentRecord>> ListRecordsAsync(
        ConsentSubjectKind subjectKind, Guid subjectId, CancellationToken cancellationToken = default);

    void Add(ConsentDocument document);

    void Add(ConsentRecord record);
}
