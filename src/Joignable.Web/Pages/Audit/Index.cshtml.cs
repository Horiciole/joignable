using Joignable.Application.Notifications;
using Joignable.Application.Reports;
using Joignable.Domain.Notifications;
using Joignable.Web.Infrastructure;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Joignable.Web.Pages.Audit;

/// <summary>Écran 4 « Journal d’accès » (JOI-037) et notifications (JOI-036).</summary>
public sealed class IndexModel(ReportService reports, INotificationRepository notifications) : PageModel
{
    public IReadOnlyList<JournalEntry> Entries { get; private set; } = [];

    public IReadOnlyList<Notification> Notifications { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        Notifications = await notifications.ListAsync(User.Id(), 20, cancellationToken);
        Entries = await reports.JournalAsync(User.Id(), 100, cancellationToken);
    }
}
