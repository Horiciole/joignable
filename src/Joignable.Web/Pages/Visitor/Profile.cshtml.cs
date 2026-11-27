using Joignable.Application.Users;
using Joignable.Web.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;

namespace Joignable.Web.Pages.Visitor;

/// <summary>
/// Écran 6 : page publique du QR (JOI-022). Jeton inconnu, révoqué ou profil supprimé : la même page 404.
/// Aucune ressource tierce, <c>noindex</c> et <c>no-store</c> (en-têtes posés par <c>SecurityHeadersMiddleware</c>).
/// </summary>
[EnableRateLimiting(RateLimits.PublicToken)]
public sealed class ProfileModel(IProfileRepository profiles) : PageModel
{
    public string? FirstName { get; private set; }

    public string Token { get; private set; } = string.Empty;

    public async Task<IActionResult> OnGetAsync(string token, CancellationToken cancellationToken)
    {
        var profile = token.Length is > 0 and <= 43 ? await profiles.FindByPublicTokenAsync(token, cancellationToken) : null;
        if (profile is null)
        {
            return NotFound();
        }

        Token = profile.PublicToken;
        FirstName = profile.ShowFirstName ? profile.FirstName : null;
        return Page();
    }
}
