using Joignable.Application.Abstractions;
using Joignable.Application.Audit;
using Joignable.Domain.Audit;
using Joignable.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Joignable.Infrastructure.Audit;

internal sealed class AuditLog(JoignableDbContext db, ILookupHasher hasher, IClock clock) : IAuditLog
{
    // Clés des verrous consultatifs PostgreSQL : une par journal, pour garder l’ordre de la chaîne.
    internal const long AccessLogLockKey = 0x4A4F_4943_4143_4301; // « JOICACC »
    internal const long AdminAuditLogLockKey = 0x4A4F_4943_4144_4D01; // « JOICADM »

    public async Task<long> AppendAccessAsync(AccessLogRecord record, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(record);

        var entry = AccessLogEntry.Create(
            AuditChain.Normalize(clock.UtcNow),
            record.RequestId,
            record.RequesterId,
            record.ProfileId,
            record.RelationId,
            record.Action,
            HashOrNull("ip", record.IpAddress),
            HashOrNull("device", record.Device));

        await AppendAsync(
            AccessLogLockKey,
            db.AccessLog.OrderByDescending(e => e.Id).Select(e => e.RowHash),
            prev => entry.Seal(prev, AuditChain.ComputeRowHash(prev, entry.CanonicalFields())),
            entry,
            cancellationToken);
        return entry.Id;
    }

    public async Task<long> AppendAdminAsync(AdminAuditRecord record, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(record);

        var entry = AdminAuditEntry.Create(
            AuditChain.Normalize(clock.UtcNow),
            record.AdminId,
            record.Action,
            record.TargetKind,
            record.TargetId,
            record.Reason);

        await AppendAsync(
            AdminAuditLogLockKey,
            db.AdminAuditLog.OrderByDescending(e => e.Id).Select(e => e.RowHash),
            prev => entry.Seal(prev, AuditChain.ComputeRowHash(prev, entry.CanonicalFields())),
            entry,
            cancellationToken);
        return entry.Id;
    }

    private async Task AppendAsync(
        long lockKey, IQueryable<byte[]> lastHashes, Action<byte[]> seal, object entry, CancellationToken cancellationToken)
    {
        var ownTransaction = db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(cancellationToken)
            : null;

        try
        {
            // Libéré à la fin de la transaction : deux ajouts ne lisent jamais la même empreinte précédente.
            await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({lockKey})", cancellationToken);

            var prev = await lastHashes.FirstOrDefaultAsync(cancellationToken) ?? AuditChain.Genesis;
            seal(prev);
            db.Add(entry);
            await db.SaveChangesAsync(cancellationToken);

            if (ownTransaction is not null)
            {
                await ownTransaction.CommitAsync(cancellationToken);
            }
        }
        finally
        {
            if (ownTransaction is not null)
            {
                await ownTransaction.DisposeAsync();
            }
        }
    }

    // Préfixe par usage : une même valeur ne donne pas la même empreinte qu’un numéro de téléphone.
    private byte[]? HashOrNull(string purpose, string? value) =>
        string.IsNullOrEmpty(value) ? null : hasher.Hash($"{purpose}:{value}");
}

internal sealed class AuditChainVerifier(JoignableDbContext db) : IAuditChainVerifier
{
    public Task<AuditChainReport> VerifyAsync(
        AuditJournal journal, AuditChainAnchor? anchor = null, CancellationToken cancellationToken = default)
    {
        var fromId = anchor?.LastId ?? 0;
        var start = anchor?.RowHash ?? AuditChain.Genesis;

        return journal switch
        {
            AuditJournal.AccessLog => VerifyAsync(
                db.AccessLog.AsNoTracking().Where(e => e.Id > fromId).OrderBy(e => e.Id).AsAsyncEnumerable(),
                e => (e.Id, e.PrevHash, e.RowHash, e.CanonicalFields()),
                start,
                cancellationToken),
            AuditJournal.AdminAuditLog => VerifyAsync(
                db.AdminAuditLog.AsNoTracking().Where(e => e.Id > fromId).OrderBy(e => e.Id).AsAsyncEnumerable(),
                e => (e.Id, e.PrevHash, e.RowHash, e.CanonicalFields()),
                start,
                cancellationToken),
            _ => throw new ArgumentOutOfRangeException(nameof(journal)),
        };
    }

    private static async Task<AuditChainReport> VerifyAsync<T>(
        IAsyncEnumerable<T> rows,
        Func<T, (long Id, byte[] Prev, byte[] Row, IEnumerable<object?> Fields)> read,
        byte[] expectedPrev,
        CancellationToken cancellationToken)
    {
        long count = 0;
        await foreach (var row in rows.WithCancellation(cancellationToken))
        {
            var (id, prev, rowHash, fields) = read(row);
            count++;
            if (!prev.AsSpan().SequenceEqual(expectedPrev)
                || !rowHash.AsSpan().SequenceEqual(AuditChain.ComputeRowHash(prev, fields)))
            {
                return new AuditChainReport(count, id, null);
            }

            expectedPrev = rowHash;
        }

        return new AuditChainReport(count, null, expectedPrev);
    }
}
