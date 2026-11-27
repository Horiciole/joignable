using Joignable.Application.Reports;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Joignable.Web.Pages.Admin;

/// <summary>Signalements à instruire (JOI-041).</summary>
public sealed class ReportsModel(ReportService reports) : PageModel
{
    public IReadOnlyList<Domain.Reports.Report> Reports { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken cancellationToken) => Reports = await reports.ListOpenAsync(cancellationToken);
}
