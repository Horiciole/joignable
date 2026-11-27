using Joignable.Application.Identity;
using Joignable.Domain.Identity;
using Joignable.Web.Account;
using Joignable.Web.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Joignable.Web.Pages.Admin;

/// <summary>Examen d’une pièce (JOI-031) : images déchiffrées en flux, jamais en cache ; décision journalisée.</summary>
[RequireRecentSecondFactor]
public sealed class IdentityModel(IdentityService identities) : PageModel
{
    public IdentityCheck? Check { get; private set; }

    [BindProperty]
    public string? RejectReason { get; set; }

    public async Task<IActionResult> OnGetAsync(Guid id, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        Check = await identities.FindAsync(id, cancellationToken);
        return Check is null ? NotFound() : Page();
    }

    public async Task<IActionResult> OnGetFileAsync(Guid id, string kind, CancellationToken cancellationToken)
    {
        if (kind is not (IdentityService.Document or IdentityService.Selfie))
        {
            return NotFound();
        }

        var bytes = await identities.ReadFileAsync(User.Id(), id, kind, cancellationToken);
        if (bytes is null)
        {
            return NotFound();
        }

        Response.Headers.CacheControl = "no-store";
        return File(bytes, "image/jpeg");
    }

    public async Task<IActionResult> OnPostApproveAsync(Guid id, CancellationToken cancellationToken)
    {
        await identities.ApproveAsync(User.Id(), id, cancellationToken);
        return Redirect("/admin/identites");
    }

    public async Task<IActionResult> OnPostRejectAsync(Guid id, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(RejectReason))
        {
            Check = await identities.FindAsync(id, cancellationToken);
            ModelState.AddModelError(nameof(RejectReason), "Donnez le motif du refus : il est transmis au demandeur.");
            return Check is null ? NotFound() : Page();
        }

        await identities.RejectAsync(User.Id(), id, RejectReason, cancellationToken);
        return Redirect("/admin/identites");
    }
}
