using Joignable.Application.Users;
using Joignable.Web.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;

namespace Joignable.Web.Pages.Visitor;

/// <summary>Code court tapé ou reçu par lien (JOI-022) : redirige vers la page du QR, ou « introuvable » (404, toujours le même).</summary>
[EnableRateLimiting(RateLimits.PublicToken)]
public sealed class ByCodeModel(IProfileRepository profiles) : PageModel
{
    [BindProperty(SupportsGet = true)]
    public string? Code { get; set; }

    public bool NotFoundMessage { get; private set; }

    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken) =>
        string.IsNullOrWhiteSpace(Code) ? Page() : await ResolveAsync(cancellationToken);

    public Task<IActionResult> OnPostAsync(CancellationToken cancellationToken) => ResolveAsync(cancellationToken);

    private async Task<IActionResult> ResolveAsync(CancellationToken cancellationToken)
    {
        var code = Domain.Profiles.Profile.NormalizeShortCode(Code);
        var profile = code.Length == Domain.Profiles.Profile.ShortCodeLength
            ? await profiles.FindByShortCodeAsync(code, cancellationToken)
            : null;
        if (profile is not null)
        {
            return Redirect($"/p/{profile.PublicToken}");
        }

        NotFoundMessage = true;
        Response.StatusCode = StatusCodes.Status404NotFound;
        return Page();
    }
}
