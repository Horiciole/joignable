using Joignable.Application.Reports;
using Joignable.Domain.Access;
using Joignable.Domain.Audit;
using Joignable.Domain.Enums;
using Joignable.Web.Account;
using Joignable.Web.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Joignable.Web.Pages.Admin;

/// <summary>Instruction d’un signalement et sanction (JOI-041) ; second facteur récent exigé.</summary>
[RequireRecentSecondFactor]
public sealed class ReportModel(ReportService reports) : PageModel
{
    public Domain.Reports.Report? Report { get; private set; }

    public AccessLogEntry? Entry { get; private set; }

    public AccessRequest? AccessRequest { get; private set; }

    public string RequesterName { get; private set; } = "—";

    public UserStatus RequesterStatus { get; private set; }

    [BindProperty]
    public bool Upheld { get; set; }

    [BindProperty]
    public Sanction Sanction { get; set; }

    [BindProperty]
    public string? Decision { get; set; }

    public async Task<IActionResult> OnGetAsync(Guid id, CancellationToken cancellationToken) =>
        await LoadAsync(id, cancellationToken) ? Page() : NotFound();

    public async Task<IActionResult> OnPostAsync(Guid id, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(Decision))
        {
            ModelState.AddModelError(nameof(Decision), "Motivez la décision : elle est journalisée et transmise à l’auteur.");
            return await LoadAsync(id, cancellationToken) ? Page() : NotFound();
        }

        return await reports.DecideAsync(User.Id(), id, Upheld, Upheld ? Sanction : Sanction.None, Decision, cancellationToken)
            ? Redirect("/admin/signalements")
            : NotFound();
    }

    private async Task<bool> LoadAsync(Guid id, CancellationToken cancellationToken)
    {
        if (await reports.ReviewAsync(User.Id(), id, cancellationToken) is not { } review)
        {
            return false;
        }

        (Report, Entry, AccessRequest, RequesterName, RequesterStatus) = review;
        return true;
    }
}
