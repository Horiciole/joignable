using System.Security.Claims;
using Joignable.Domain.Audit;
using Joignable.Domain.Enums;
using Joignable.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Joignable.Web.Pages.Admin;

/// <summary>Tableau de bord du super administrateur : files en attente et alertes (JOI-040).</summary>
public sealed class IndexModel(JoignableDbContext db, TimeProvider time) : PageModel
{
    public int OutboxPending { get; private set; }

    public int OutboxFailedLastWeek { get; private set; }

    public int RecoveryCodesLeft { get; private set; }

    public int IdentitiesPending { get; private set; }

    /// <summary>Suivi du pilote (JOI-050), sur les 30 derniers jours.</summary>
    public IReadOnlyList<(string Label, string Value)> PilotStats { get; private set; } = [];

    public int ReportsOpen { get; private set; }

    public IReadOnlyList<AdminAuditEntry> RecentActions { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var adminId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

        OutboxPending = await db.Outbox.CountAsync(m => m.Status == OutboxStatus.Pending, cancellationToken);
        var weekAgo = now.AddDays(-7);
        OutboxFailedLastWeek = await db.Outbox.CountAsync(m => m.Status == OutboxStatus.Failed && m.CreatedAt >= weekAgo, cancellationToken);
        IdentitiesPending = await db.IdentityChecks.CountAsync(c => c.Status == IdentityCheckStatus.Submitted, cancellationToken);
        ReportsOpen = await db.Reports.CountAsync(r => r.Status == ReportStatus.New || r.Status == ReportStatus.UnderReview, cancellationToken);
        RecoveryCodesLeft = await db.RecoveryCodes.CountAsync(c => c.UserId == adminId && c.UsedAt == null, cancellationToken);
        var month = now.AddDays(-30);
        var verifications = await db.Verifications.Where(v => v.CreatedAt >= month).GroupBy(v => new { v.Channel, v.Status })
            .Select(g => new { g.Key.Channel, g.Key.Status, Count = g.Count() }).ToListAsync(cancellationToken);
        int Count(VerificationChannel channel, VerificationStatus? status = null) =>
            verifications.Where(v => v.Channel == channel && (status is null || v.Status == status)).Sum(v => v.Count);
        var whatsApp = Count(VerificationChannel.WhatsApp);
        var whatsAppOk = Count(VerificationChannel.WhatsApp, VerificationStatus.Verified);
        PilotStats =
        [
            ("Titulaires inscrits", (await db.Profiles.CountAsync(p => p.DeletedAt == null, cancellationToken)).ToString(System.Globalization.CultureInfo.InvariantCulture)),
            ("Proches validés", (await db.Relations.CountAsync(r => r.Status == RelationStatus.Validated, cancellationToken)).ToString(System.Globalization.CultureInfo.InvariantCulture)),
            ("Vérifications WhatsApp réussies", whatsApp == 0 ? "—" : $"{whatsAppOk} sur {whatsApp} ({100 * whatsAppOk / whatsApp} %)"),
            ("Recours au SMS", $"{Count(VerificationChannel.Sms)} (dont {Count(VerificationChannel.Sms, VerificationStatus.Verified)} réussis)"),
            ("Demandes d’accès", (await db.AccessRequests.CountAsync(r => r.CreatedAt >= month, cancellationToken)).ToString(System.Globalization.CultureInfo.InvariantCulture)),
            ("dont refusées", (await db.AccessRequests.CountAsync(r => r.CreatedAt >= month && r.Outcome == AccessRequestOutcome.Denied, cancellationToken)).ToString(System.Globalization.CultureInfo.InvariantCulture)),
            ("Signalements", (await db.Reports.CountAsync(r => r.CreatedAt >= month, cancellationToken)).ToString(System.Globalization.CultureInfo.InvariantCulture)),
        ];
        RecentActions = await db.AdminAuditLog.AsNoTracking().OrderByDescending(e => e.Id).Take(10).ToListAsync(cancellationToken);
    }
}
