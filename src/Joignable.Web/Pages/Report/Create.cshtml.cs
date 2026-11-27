using System.ComponentModel.DataAnnotations;
using Joignable.Application.Reports;
using Joignable.Web.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Joignable.Web.Pages.Report;

/// <summary>Signaler un abus sur une ligne du journal (JOI-038) : titulaire, proche avec un compte, ou demandeur.</summary>
[Authorize]
public sealed class CreateModel(ReportService reports) : PageModel
{
    [BindProperty, Required(ErrorMessage = "Décrivez ce qui s’est passé."), StringLength(Domain.Reports.Report.TextMaxLength, MinimumLength = 10, ErrorMessage = "Entre 10 et 2000 caractères.")]
    public string? Text { get; set; }

    public bool Sent { get; private set; }

    public async Task<IActionResult> OnGetAsync(long id, CancellationToken cancellationToken) =>
        await reports.AuthorizeAsync(User.Id(), id, cancellationToken) is null ? NotFound() : Page();

    public async Task<IActionResult> OnPostAsync(long id, CancellationToken cancellationToken)
    {
        if (await reports.AuthorizeAsync(User.Id(), id, cancellationToken) is null)
        {
            return NotFound();
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        Sent = await reports.CreateAsync(User.Id(), id, Text!, cancellationToken) is not null;
        return Page();
    }
}
