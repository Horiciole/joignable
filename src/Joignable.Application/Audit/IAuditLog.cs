using Joignable.Domain.Enums;

namespace Joignable.Application.Audit;

/// <summary>Révélation ou relais à tracer. L’adresse et l’appareil ne sont gardés qu’en empreinte.</summary>
public sealed record AccessLogRecord(
    Guid RequestId,
    Guid RequesterId,
    Guid ProfileId,
    Guid? RelationId,
    AccessAction Action,
    string? IpAddress,
    string? Device);

/// <summary>Geste d’administration à tracer. Le motif ne doit contenir aucune coordonnée.</summary>
public sealed record AdminAuditRecord(
    Guid AdminId,
    string Action,
    string TargetKind,
    string? TargetId,
    string? Reason);

/// <summary>
/// Écriture dans les journaux à ajout seul (spécifications §8). Chaque ajout est enregistré tout de suite,
/// sous verrou consultatif, dans la transaction en cours s’il y en a une (la ligne n’existe alors
/// qu’avec le reste de l’opération), sinon dans sa propre transaction.
/// </summary>
public interface IAuditLog
{
    /// <summary>Renvoie l’identifiant de la ligne créée.</summary>
    Task<long> AppendAccessAsync(AccessLogRecord record, CancellationToken cancellationToken = default);

    /// <summary>Renvoie l’identifiant de la ligne créée.</summary>
    Task<long> AppendAdminAsync(AdminAuditRecord record, CancellationToken cancellationToken = default);
}

/// <summary>Point de départ d’une vérification : dernière ligne purgée et son empreinte (JOI-044).</summary>
public sealed record AuditChainAnchor(long LastId, byte[] RowHash);

/// <summary>Résultat d’une vérification de chaîne. <see cref="FirstBrokenId"/> est nul si la chaîne est intacte.</summary>
public sealed record AuditChainReport(long RowsChecked, long? FirstBrokenId, byte[]? LastRowHash)
{
    public bool IsIntact => FirstBrokenId is null;
}

public enum AuditJournal { AccessLog, AdminAuditLog }

/// <summary>Recalcule toute la chaîne d’un journal (tâche hebdomadaire, JOI-044).</summary>
public interface IAuditChainVerifier
{
    Task<AuditChainReport> VerifyAsync(
        AuditJournal journal, AuditChainAnchor? anchor = null, CancellationToken cancellationToken = default);
}
