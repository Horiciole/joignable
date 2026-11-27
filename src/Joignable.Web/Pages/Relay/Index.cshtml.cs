using Joignable.Application.Access;
using Joignable.Web.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Joignable.Web.Pages.Relay;

/// <summary>Demande relayée, vue par le proche en mode « par l’application » (JOI-034).</summary>
[Authorize]
public sealed class IndexModel(RelayService relays) : PageModel
{
    public RelayView? View { get; private set; }

    public async Task<IActionResult> OnGetAsync(Guid id, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        View = await relays.FindAsync(User.Id(), id, cancellationToken);
        return View is null ? NotFound() : Page();
    }
}
