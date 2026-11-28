using Joignable.Application.Abstractions;
using Joignable.Application.Audit;
using Joignable.Application.Identity;
using Joignable.Application.Notifications;
using Joignable.Application.Outbox;
using Joignable.Application.Users;
using Joignable.Domain.Audit;
using Joignable.Domain.Enums;
using Joignable.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Joignable.Infrastructure.Jobs;

/// <summary>Durées de conservation (section <c>Retention</c>) : valeurs proposées, à valider avec le juriste (JOI-007).</summary>
public sealed class RetentionOptions
{
    public const string SectionName = "Retention";

    public int AuditLogDays { get; set; } = 365;

    public int DeletedProfileDays { get; set; } = 30;
}

/// <summary>Ancrage du journal : dernière empreinte envoyée hors de la base, au super administrateur.</summary>
public sealed class AuditAnchorTemplate : IEmailTemplate
{
    public const string TemplateName = "AuditAnchor";

    public string Name => TemplateName;

    public RenderedEmail Render(IReadOnlyDictionary<string, string> data)
    {
        ArgumentNullException.ThrowIfNull(data);
        return EmailLayout.Compose(
            "Joignable : ancrage quotidien des journaux",
            [
                "Gardez cet e-mail : il permet de prouver plus tard que les journaux n’ont pas été modifiés depuis aujourd’hui.",
                $"Journal des accès : ligne {data.GetValueOrDefault("accessId", "—")}, empreinte {data.GetValueOrDefault("anchor", "—")}.",
                $"Journal d’administration : ligne {data.GetValueOrDefault("adminId", "—")}, empreinte {data.GetValueOrDefault("anchorAdmin", "—")}.",
            ]);
    }
}

/// <summary>
/// Conservation, chaque jour (JOI-044) : fichiers des pièces d’identité arrivés à échéance, profils supprimés depuis
/// 30 jours (proches et demandes avec eux), ancrage des journaux par e-mail au super administrateur.
/// </summary>
public sealed partial class RetentionJob(
    IServiceScopeFactory scopes, IOptionsMonitor<JobsOptions> options, IOptionsMonitor<RetentionOptions> retention, ILogger<RetentionJob> logger)
    : ScheduledJob(scopes, options, logger)
{
    public override string Name => "Conservation";

    public override TimeSpan Interval => TimeSpan.FromDays(1);

    public override long LockKey => 0x4A4F_4943_4A4F_4205;

    protected override async Task ExecuteOnceAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        var db = services.GetRequiredService<JoignableDbContext>();
        var now = services.GetRequiredService<IClock>().UtcNow;

        var files = services.GetRequiredService<IIdentityFileStore>();
        var expired = await services.GetRequiredService<IIdentityCheckRepository>().ListFilesToPurgeAsync(now, cancellationToken);
        foreach (var check in expired)
        {
            foreach (var key in new[] { check.DocumentBlobKey, check.SelfieBlobKey })
            {
                if (key is not null)
                {
                    await files.DeleteAsync(key, cancellationToken);
                }
            }

            check.ForgetFiles();
        }

        await db.SaveChangesAsync(cancellationToken);

        var cutoff = now.AddDays(-retention.CurrentValue.DeletedProfileDays);
        var profiles = await db.Profiles.Where(p => p.DeletedAt != null && p.DeletedAt <= cutoff).Select(p => p.Id).ToListAsync(cancellationToken);
        foreach (var id in profiles)
        {
            await db.Relations.Where(r => r.ProfileId == id).ExecuteDeleteAsync(cancellationToken);
            await db.AccessRequests.Where(r => r.ProfileId == id).ExecuteDeleteAsync(cancellationToken);
            await db.Profiles.Where(p => p.Id == id).ExecuteDeleteAsync(cancellationToken);
        }

        await SendAnchorAsync(services, db, cancellationToken);
        LogRetention(logger, expired.Count, profiles.Count);
    }

    private static async Task SendAnchorAsync(IServiceProvider services, JoignableDbContext db, CancellationToken cancellationToken)
    {
        var access = await db.AccessLog.AsNoTracking().OrderByDescending(e => e.Id).Select(e => new { e.Id, e.RowHash }).FirstOrDefaultAsync(cancellationToken);
        var admin = await db.AdminAuditLog.AsNoTracking().OrderByDescending(e => e.Id).Select(e => new { e.Id, e.RowHash }).FirstOrDefaultAsync(cancellationToken);
        var outbox = services.GetRequiredService<OutboxWriter>();
        var contacts = services.GetRequiredService<UserContacts>();
        foreach (var user in await services.GetRequiredService<IUserRepository>().ListByRoleAsync(UserRole.SuperAdmin, cancellationToken))
        {
            if (user.EmailVerifiedAt is not null && contacts.ReadEmail(user) is { } email)
            {
                outbox.EnqueueEmail(email, AuditAnchorTemplate.TemplateName, new Dictionary<string, string>
                {
                    ["accessId"] = access?.Id.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "—",
                    ["anchor"] = access is null ? "—" : Convert.ToHexStringLower(access.RowHash),
                    ["adminId"] = admin?.Id.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "—",
                    ["anchorAdmin"] = admin is null ? "—" : Convert.ToHexStringLower(admin.RowHash),
                });
            }
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Conservation : {Files} pièce(s) d’identité effacée(s), {Profiles} profil(s) purgé(s)")]
    private static partial void LogRetention(ILogger logger, int files, int profiles);
}

/// <summary>
/// Vérification de toute la chaîne des deux journaux, chaque semaine (JOI-044), depuis le dernier point de contrôle.
/// Rupture : alerte (journal technique au niveau Erreur et notification au super administrateur).
/// </summary>
public sealed partial class ChainVerificationJob(
    IServiceScopeFactory scopes, IOptionsMonitor<JobsOptions> options, ILogger<ChainVerificationJob> logger)
    : ScheduledJob(scopes, options, logger)
{
    public override string Name => "Vérification des journaux";

    public override TimeSpan Interval => TimeSpan.FromDays(7);

    public override long LockKey => 0x4A4F_4943_4A4F_4206;

    protected override async Task ExecuteOnceAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        var db = services.GetRequiredService<JoignableDbContext>();
        var verifier = services.GetRequiredService<IAuditChainVerifier>();
        foreach (var journal in Enum.GetValues<AuditJournal>())
        {
            var checkpoint = await db.AuditCheckpoints.AsNoTracking().Where(c => c.Journal == journal.ToString())
                .OrderByDescending(c => c.LastId).FirstOrDefaultAsync(cancellationToken);
            var report = await verifier.VerifyAsync(journal, checkpoint is null ? null : new AuditChainAnchor(checkpoint.LastId, checkpoint.RowHash), cancellationToken);
            var name = journal.ToString();
            if (report.IsIntact)
            {
                LogIntact(logger, name, report.RowsChecked);
                continue;
            }

            var brokenId = report.FirstBrokenId!.Value;
            LogBroken(logger, name, brokenId);
            var notifications = services.GetRequiredService<NotificationService>();
            foreach (var admin in await services.GetRequiredService<IUserRepository>().ListByRoleAsync(UserRole.SuperAdmin, cancellationToken))
            {
                await notifications.NotifyAsync(admin.Id, NotificationKind.ReportUpdated,
                    $"ALERTE : la chaîne du journal {journal} est rompue à la ligne {report.FirstBrokenId}. Suivez la procédure d’incident.", "/admin", cancellationToken);
            }

            await db.SaveChangesAsync(cancellationToken);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Journal {Journal} intact ({Rows} lignes vérifiées)")]
    private static partial void LogIntact(ILogger logger, string journal, long rows);

    [LoggerMessage(Level = LogLevel.Error, Message = "ALERTE : chaîne du journal {Journal} rompue à la ligne {Id}")]
    private static partial void LogBroken(ILogger logger, string journal, long id);
}

/// <summary>
/// Purge des journaux de plus de 12 mois, chaque mois (JOI-044) : point de contrôle de la chaîne d’abord, puis
/// suppression par le rôle PostgreSQL <c>joignable_maintenance</c> (<c>ConnectionStrings:Maintenance</c>) ; le rôle de
/// l’application, lui, ne peut toujours rien supprimer. Sans cette connexion, la purge est sautée (avertissement).
/// </summary>
public sealed partial class AuditPurgeJob(
    IServiceScopeFactory scopes, IOptionsMonitor<JobsOptions> options, IOptionsMonitor<RetentionOptions> retention,
    IConfiguration configuration, ILogger<AuditPurgeJob> logger)
    : ScheduledJob(scopes, options, logger)
{
    public override string Name => "Purge des journaux";

    public override TimeSpan Interval => TimeSpan.FromDays(30);

    public override long LockKey => 0x4A4F_4943_4A4F_4207;

    protected override async Task ExecuteOnceAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        var maintenance = configuration.GetConnectionString("Maintenance");
        if (string.IsNullOrWhiteSpace(maintenance))
        {
            LogSkipped(logger);
            return;
        }

        var db = services.GetRequiredService<JoignableDbContext>();
        var now = services.GetRequiredService<IClock>().UtcNow;
        var cutoff = now.AddDays(-retention.CurrentValue.AuditLogDays);

        var access = await db.AccessLog.AsNoTracking().Where(e => e.At < cutoff).OrderByDescending(e => e.Id).Select(e => new { e.Id, e.RowHash }).FirstOrDefaultAsync(cancellationToken);
        var admin = await db.AdminAuditLog.AsNoTracking().Where(e => e.At < cutoff).OrderByDescending(e => e.Id).Select(e => new { e.Id, e.RowHash }).FirstOrDefaultAsync(cancellationToken);
        if (access is not null)
        {
            db.AuditCheckpoints.Add(AuditCheckpoint.Create(nameof(AuditJournal.AccessLog), access.Id, access.RowHash, now));
        }

        if (admin is not null)
        {
            db.AuditCheckpoints.Add(AuditCheckpoint.Create(nameof(AuditJournal.AdminAuditLog), admin.Id, admin.RowHash, now));
        }

        await db.SaveChangesAsync(cancellationToken);

        await using var connection = new NpgsqlConnection(maintenance);
        await connection.OpenAsync(cancellationToken);
        var deleted = 0;
        foreach (var (table, lastId) in new[] { ("AccessLog", access?.Id), ("AdminAuditLog", admin?.Id) })
        {
            if (lastId is null)
            {
                continue;
            }

            await using var command = new NpgsqlCommand($"DELETE FROM \"{table}\" WHERE \"Id\" <= $1", connection);
            command.Parameters.AddWithValue(lastId.Value);
            deleted += await command.ExecuteNonQueryAsync(cancellationToken);
        }

        LogPurged(logger, deleted);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Purge des journaux sautée : ConnectionStrings:Maintenance n’est pas configurée")]
    private static partial void LogSkipped(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Purge des journaux : {Count} ligne(s) de plus de 12 mois supprimée(s) après point de contrôle")]
    private static partial void LogPurged(ILogger logger, int count);
}
