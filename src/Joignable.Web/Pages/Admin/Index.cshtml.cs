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
        RecentActions = await db.AdminAuditLog.AsNoTracking().OrderByDescending(e => e.Id).Take(10).ToListAsync(cancellationToken);
    }
}
