namespace Joignable.Domain.Audit;

/// <summary>
/// Point de contrôle d’un journal avant une purge (JOI-044) : dernière ligne supprimée et son empreinte. La vérification
/// de la chaîne repart de là, et prouve qu’aucune ligne conservée n’a été retirée ni modifiée.
/// </summary>
public sealed class AuditCheckpoint
{
    private AuditCheckpoint()
    {
    }

    public Guid Id { get; private set; }

    /// <summary><c>AccessLog</c> ou <c>AdminAuditLog</c>.</summary>
    public string Journal { get; private set; } = string.Empty;

    public long LastId { get; private set; }

    public byte[] RowHash { get; private set; } = [];

    public DateTimeOffset At { get; private set; }

    public static AuditCheckpoint Create(string journal, long lastId, byte[] rowHash, DateTimeOffset now) =>
        new() { Id = Guid.CreateVersion7(now), Journal = journal, LastId = lastId, RowHash = rowHash, At = now };
}
