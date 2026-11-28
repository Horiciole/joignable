using Joignable.Application.Users;
using Joignable.Web.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;

namespace Joignable.Web.Pages.Visitor;

/// <summary>Code court tapé ou reçu par lien (JOI-022) : redirige vers la page du QR, ou « introuvable » (404, toujours le même).</summary>
[EnableRateLimiting(RateLimits.PublicToken)]
public sealed class ByCodeModel(IProfileRepository profiles, Joignable.Web.Security.CaptchaGate captcha) : PageModel
{
    [BindProperty(SupportsGet = true)]
    public string? Code { get; set; }

    public bool NotFoundMessage { get; private set; }

    /// <summary>Trop de codes introuvables depuis cette adresse aujourd’hui : captcha exigé (JOI-043).</summary>
    public bool CaptchaRequired { get; private set; }

    public bool CaptchaAvailable => captcha.CanSolve;

    [BindProperty(Name = Joignable.Web.Security.CaptchaGate.SimulatedField)]
    public string? CaptchaValue { get; set; }

    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken) =>
        string.IsNullOrWhiteSpace(Code) ? Page() : await ResolveAsync(cancellationToken);

    public Task<IActionResult> OnPostAsync(CancellationToken cancellationToken) => ResolveAsync(cancellationToken);

    private async Task<IActionResult> ResolveAsync(CancellationToken cancellationToken)
    {
        var address = HttpContext.Connection.RemoteIpAddress;
        if (captcha.Required(address) && !captcha.TrySolve(address, CaptchaValue))
        {
            CaptchaRequired = true;
            Response.StatusCode = StatusCodes.Status429TooManyRequests;
            return Page();
        }

        var code = Domain.Profiles.Profile.NormalizeShortCode(Code);
        var profile = code.Length == Domain.Profiles.Profile.ShortCodeLength
            ? await profiles.FindByShortCodeAsync(code, cancellationToken)
            : null;
        if (profile is not null)
        {
            return Redirect($"/p/{profile.PublicToken}");
        }

        captcha.RecordNotFound(address);
        NotFoundMessage = true;
        Response.StatusCode = StatusCodes.Status404NotFound;
        return Page();
    }
}
