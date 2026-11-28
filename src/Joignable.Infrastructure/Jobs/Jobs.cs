using Joignable.Application.Abstractions;
using Joignable.Application.Outbox;
using Joignable.Application.Verifications;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Joignable.Infrastructure.Jobs;

/// <summary>Envoi des e-mails de l’Outbox, toutes les 15 secondes.</summary>
public sealed partial class OutboxDispatchJob(
    IServiceScopeFactory scopes, IOptionsMonitor<JobsOptions> options, ILogger<OutboxDispatchJob> logger)
    : ScheduledJob(scopes, options, logger)
{
    public override string Name => "Outbox";

    public override TimeSpan Interval => TimeSpan.FromSeconds(15);

    public override long LockKey => 0x4A4F_4943_4A4F_4201; // « JOICJOB » 1

    protected override async Task ExecuteOnceAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        var result = await services.GetRequiredService<OutboxDispatcher>().DispatchDueAsync(cancellationToken);
        if (result.Sent + result.Retried > 0)
        {
            LogResult(logger, result.Sent, result.Retried);
        }

        foreach (var id in result.Abandoned)
        {
            // Alerte : niveau Erreur, repris par la supervision (JOI-046). Identifiant seulement.
            LogAbandoned(logger, id);
        }

        if (result.QuotaReached)
        {
            LogQuota(logger);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Outbox : {Sent} e-mail(s) envoyé(s), {Retried} à réessayer")]
    private static partial void LogResult(ILogger logger, int sent, int retried);

    [LoggerMessage(Level = LogLevel.Error, Message = "ALERTE Outbox : e-mail {OutboxId} abandonné après ses essais")]
    private static partial void LogAbandoned(ILogger logger, Guid outboxId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Outbox : quota horaire d’envoi atteint, reprise à l’heure suivante")]
    private static partial void LogQuota(ILogger logger);
}

/// <summary>Expiration des vérifications échues, toutes les 10 minutes.</summary>
public sealed partial class ExpirationJob(
    IServiceScopeFactory scopes, IOptionsMonitor<JobsOptions> options, ILogger<ExpirationJob> logger)
    : ScheduledJob(scopes, options, logger)
{
    public override string Name => "Expiration";

    public override TimeSpan Interval => TimeSpan.FromMinutes(10);

    public override long LockKey => 0x4A4F_4943_4A4F_4202; // « JOICJOB » 2

    protected override async Task ExecuteOnceAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        var now = services.GetRequiredService<IClock>().UtcNow;
        var verifications = await services.GetRequiredService<IVerificationRepository>().ExpireDueAsync(now, cancellationToken);
        var invites = await services.GetRequiredService<Application.Relations.IRelationRepository>().ExpireInvitesAsync(now, cancellationToken);
        if (verifications + invites > 0)
        {
            LogExpired(logger, verifications, invites);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Expiration : {Count} vérification(s), {Invites} invitation(s) de proches")]
    private static partial void LogExpired(ILogger logger, int count, int invites);
}

/// <summary>
/// Réécriture, chaque jour, des valeurs chiffrées avec une ancienne clé (rotation, spécifications §8) :
/// coordonnées et secrets des comptes, destinataires de l’Outbox en attente. Par lots, sans tout charger.
/// </summary>
public sealed partial class ReencryptionJob(
    IServiceScopeFactory scopes, IOptionsMonitor<JobsOptions> options, ILogger<ReencryptionJob> logger)
    : ScheduledJob(scopes, options, logger)
{
    private const int BatchSize = 200;

    public override string Name => "Rechiffrement";

    public override TimeSpan Interval => TimeSpan.FromDays(1);

    public override long LockKey => 0x4A4F_4943_4A4F_4203; // « JOICJOB » 3

    protected override async Task ExecuteOnceAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        var db = services.GetRequiredService<Persistence.JoignableDbContext>();
        var contacts = services.GetRequiredService<Application.Users.UserContacts>();
        var encryptor = services.GetRequiredService<IFieldEncryptor>();
        var rewritten = 0;

        var after = Guid.Empty;
        while (true)
        {
            var batch = await db.Users.Where(u => u.Id.CompareTo(after) > 0).OrderBy(u => u.Id).Take(BatchSize)
                .ToListAsync(cancellationToken);
            if (batch.Count == 0)
            {
                break;
            }

            rewritten += batch.Count(contacts.Reencrypt);
            await db.SaveChangesAsync(cancellationToken);
            db.ChangeTracker.Clear();
            after = batch[^1].Id;
        }

        var relations = await db.Relations.Where(r => r.PhoneEnc != null).ToListAsync(cancellationToken);
        foreach (var relation in relations.Where(r => encryptor.NeedsReencryption(r.PhoneEnc!) || (r.EmailEnc is not null && encryptor.NeedsReencryption(r.EmailEnc))))
        {
            var relationContacts = services.GetRequiredService<Application.Relations.RelationContacts>();
            var phone = relationContacts.ReadPhone(relation)!;
            var email = relationContacts.ReadEmail(relation);
            var (phoneEnc, phoneHash, emailEnc) = relationContacts.Encrypt(relation.Id, phone, email);
            relation.ReplaceCiphertexts(phoneEnc, emailEnc);
            rewritten++;
        }

        var pending = await db.Outbox.Where(m => m.Status == Domain.Enums.OutboxStatus.Pending).ToListAsync(cancellationToken);
        foreach (var message in pending.Where(m => encryptor.NeedsReencryption(m.ToEnc)))
        {
            message.ReplaceRecipientCiphertext(encryptor.Encrypt(
                encryptor.Decrypt(message.ToEnc, message.Id, OutboxWriter.ToColumn), message.Id, OutboxWriter.ToColumn));
            rewritten++;
        }

        await db.SaveChangesAsync(cancellationToken);
        if (rewritten > 0)
        {
            LogRewritten(logger, rewritten);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Rechiffrement : {Count} ligne(s) réécrite(s) avec la clé courante")]
    private static partial void LogRewritten(ILogger logger, int count);
}

/// <summary>
/// Détection d’abus, toutes les 15 minutes (JOI-043) : beaucoup de profils différents avec le même motif, rafales
/// nocturnes, compte neuf qui cherche beaucoup. Chaque cas ouvre un signalement « Système » (un seul ouvert par
/// demandeur) et alerte le super administrateur.
/// </summary>
public sealed partial class AbuseDetectionJob(
    IServiceScopeFactory scopes, IOptionsMonitor<JobsOptions> options, ILogger<AbuseDetectionJob> logger)
    : ScheduledJob(scopes, options, logger)
{
    public const int SameReasonProfiles = 4;
    public const int NightRequests = 3;
    public const int NewAccountSearches = 8;

    public override string Name => "Détection d’abus";

    public override TimeSpan Interval => TimeSpan.FromMinutes(15);

    public override long LockKey => 0x4A4F_4943_4A4F_4204; // « JOICJOB » 4

    protected override async Task ExecuteOnceAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        var db = services.GetRequiredService<Persistence.JoignableDbContext>();
        var now = services.GetRequiredService<IClock>().UtcNow;
        var since = now.AddHours(-24);
        var findings = new Dictionary<Guid, string>();

        var requests = await db.AccessRequests.AsNoTracking().Where(r => r.CreatedAt >= since)
            .Select(r => new { r.RequesterId, r.ProfileId, r.Reason, r.CreatedAt }).ToListAsync(cancellationToken);
        foreach (var group in requests.GroupBy(r => (r.RequesterId, r.Reason)))
        {
            var profiles = group.Select(r => r.ProfileId).Distinct().Count();
            if (profiles >= SameReasonProfiles)
            {
                findings.TryAdd(group.Key.RequesterId, $"{profiles} profils différents en 24 h avec le même motif.");
            }
        }

        foreach (var group in requests.Where(r => IsNight(r.CreatedAt)).GroupBy(r => r.RequesterId))
        {
            if (group.Count() >= NightRequests)
            {
                findings.TryAdd(group.Key, $"{group.Count()} demandes la nuit (entre 0 h et 5 h, heure du Cameroun).");
            }
        }

        var newAccounts = await db.ProfileSearches.AsNoTracking().Where(s => s.At >= since)
            .Join(db.Users.Where(u => u.CreatedAt >= now.AddDays(-7)), s => s.RequesterId, u => u.Id, (s, u) => s.RequesterId)
            .GroupBy(id => id).Select(g => new { RequesterId = g.Key, Count = g.Count() })
            .Where(g => g.Count >= NewAccountSearches).ToListAsync(cancellationToken);
        foreach (var account in newAccounts)
        {
            findings.TryAdd(account.RequesterId, $"Compte de moins de 7 jours : {account.Count} recherches en 24 h.");
        }

        var notifications = services.GetRequiredService<Application.Notifications.NotificationService>();
        var admins = await services.GetRequiredService<Application.Users.IUserRepository>().ListByRoleAsync(Domain.Enums.UserRole.SuperAdmin, cancellationToken);
        var created = 0;
        foreach (var (requesterId, reason) in findings)
        {
            var alreadyOpen = await db.Reports.AnyAsync(r => r.SubjectUserId == requesterId && r.AuthorKind == Domain.Enums.ReportAuthorKind.System
                && (r.Status == Domain.Enums.ReportStatus.New || r.Status == Domain.Enums.ReportStatus.UnderReview), cancellationToken);
            if (alreadyOpen)
            {
                continue;
            }

            var lastEntry = await db.AccessLog.AsNoTracking().Where(e => e.RequesterId == requesterId).OrderByDescending(e => e.Id)
                .Select(e => new { e.Id, e.RequestId }).FirstOrDefaultAsync(cancellationToken);
            var lastRequest = lastEntry?.RequestId
                ?? await db.AccessRequests.Where(r => r.RequesterId == requesterId).OrderByDescending(r => r.CreatedAt).Select(r => r.Id).FirstOrDefaultAsync(cancellationToken);
            db.Reports.Add(Domain.Reports.Report.Create(lastEntry?.Id ?? 0, lastRequest, Domain.Enums.ReportAuthorKind.System, null,
                $"Détection automatique : {reason}", now, requesterId));
            foreach (var admin in admins)
            {
                await notifications.NotifyAsync(admin.Id, Domain.Enums.NotificationKind.ReportUpdated, $"Signalement automatique : {reason}", "/admin/signalements", cancellationToken);
            }

            created++;
        }

        await db.SaveChangesAsync(cancellationToken);
        if (created > 0)
        {
            LogDetected(logger, created);
        }
    }

    /// <summary>Entre 0 h et 5 h, heure du Cameroun (UTC+1).</summary>
    internal static bool IsNight(DateTimeOffset at) => at.ToOffset(TimeSpan.FromHours(1)).Hour < 5;

    [LoggerMessage(Level = LogLevel.Warning, Message = "ALERTE détection d’abus : {Count} signalement(s) automatique(s)")]
    private static partial void LogDetected(ILogger logger, int count);
}
