using Joignable.Domain.Enums;

namespace Joignable.Domain.Audit;

/// <summary>
/// Ligne de <c>AccessLog</c> : une révélation ou un relais de contact. Ajout seul, chaînée par
/// <see cref="PrevHash"/> et <see cref="RowHash"/> (spécifications §8). Pas de clé étrangère :
/// la trace survit à la suppression du profil, jusqu’à la purge planifiée.
/// </summary>
public sealed class AccessLogEntry
{
    private AccessLogEntry()
    {
    }

    public long Id { get; private set; }

    public DateTimeOffset At { get; private set; }

    public Guid RequestId { get; private set; }

    public Guid RequesterId { get; private set; }

    public Guid ProfileId { get; private set; }

    public Guid? RelationId { get; private set; }

    public AccessAction Action { get; private set; }

    public byte[]? IpHash { get; private set; }

    public byte[]? DeviceHash { get; private set; }

    public byte[] PrevHash { get; private set; } = [];

    public byte[] RowHash { get; private set; } = [];

    public static AccessLogEntry Create(
        DateTimeOffset at, Guid requestId, Guid requesterId, Guid profileId, Guid? relationId,
        AccessAction action, byte[]? ipHash, byte[]? deviceHash) => new()
        {
            At = at,
            RequestId = requestId,
            RequesterId = requesterId,
            ProfileId = profileId,
            RelationId = relationId,
            Action = action,
            IpHash = ipHash,
            DeviceHash = deviceHash,
        };

    /// <summary>Contenu canonique haché : tout sauf l’identifiant (attribué par la base) et les empreintes de chaîne.</summary>
    public IEnumerable<object?> CanonicalFields() =>
        [At, RequestId, RequesterId, ProfileId, RelationId, Action.ToString(), IpHash, DeviceHash];

    public void Seal(byte[] prevHash, byte[] rowHash)
    {
        PrevHash = prevHash;
        RowHash = rowHash;
    }
}

/// <summary>Ligne de <c>AdminAuditLog</c> : un geste du super administrateur. Ajout seul, chaînée.</summary>
public sealed class AdminAuditEntry
{
    private AdminAuditEntry()
    {
    }

    public long Id { get; private set; }

    public DateTimeOffset At { get; private set; }

    public Guid AdminId { get; private set; }

    /// <summary>Geste effectué, par exemple <c>ContactViewed</c>, <c>IdentityApproved</c>.</summary>
    public string Action { get; private set; } = string.Empty;

    /// <summary>Type de l’objet visé, par exemple <c>User</c>, <c>Relation</c>, <c>Report</c>.</summary>
    public string TargetKind { get; private set; } = string.Empty;

    public string? TargetId { get; private set; }

    /// <summary>Motif saisi par l’administrateur. Ne doit contenir aucune coordonnée.</summary>
    public string? Reason { get; private set; }

    public byte[] PrevHash { get; private set; } = [];

    public byte[] RowHash { get; private set; } = [];

    public static AdminAuditEntry Create(
        DateTimeOffset at, Guid adminId, string action, string targetKind, string? targetId, string? reason)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(action);
        ArgumentException.ThrowIfNullOrWhiteSpace(targetKind);

        return new AdminAuditEntry
        {
            At = at,
            AdminId = adminId,
            Action = action,
            TargetKind = targetKind,
            TargetId = targetId,
            Reason = reason,
        };
    }

    public IEnumerable<object?> CanonicalFields() => [At, AdminId, Action, TargetKind, TargetId, Reason];

    public void Seal(byte[] prevHash, byte[] rowHash)
    {
        PrevHash = prevHash;
        RowHash = rowHash;
    }
}
