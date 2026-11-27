using Joignable.Application.Relations;
using Joignable.Application.Users;
using Joignable.Domain.Relations;
using Joignable.Web.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Joignable.Web.Pages.Profile;

/// <summary>Écran 2 « Mon profil » (JOI-020) : code, QR, proches par priorité.</summary>
public sealed class IndexModel(ProfileService profiles, RelationService relations, PublicUrls urls) : PageModel
{
    public Domain.Profiles.Profile? Profile { get; private set; }

    public IReadOnlyList<Relation> Relations { get; private set; } = [];

    public string QrDataUri { get; private set; } = string.Empty;

    public string ShareUrl { get; private set; } = string.Empty;

    [TempData]
    public string? Message { get; set; }

    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        var (profile, list) = await relations.ListAsync(User.Id(), cancellationToken);
        if (profile is null)
        {
            return NotFound();
        }

        Profile = profile;
        Relations = list;
        QrDataUri = QrCodes.DataUri(urls.Profile(profile.PublicToken));
        ShareUrl = urls.Code(profile.ShortCode);
        return Page();
    }

    /// <summary>Affaires perdues : nouveau QR et nouveau code, les anciens ne mènent plus nulle part.</summary>
    public async Task<IActionResult> OnPostRegenerateAsync(CancellationToken cancellationToken)
    {
        await profiles.RegeneratePublicIdentifiersAsync(User.Id(), cancellationToken);
        Message = "Nouveau code créé. L’ancien QR et l’ancien code ne fonctionnent plus : imprimez un nouvel autocollant.";
        return RedirectToPage();
    }

    /// <summary>Téléchargement du QR en SVG (JOI-021).</summary>
    public async Task<IActionResult> OnGetQrAsync(CancellationToken cancellationToken)
    {
        var profile = await profiles.FindAsync(User.Id(), cancellationToken);
        if (profile is null)
        {
            return NotFound();
        }

        Response.Headers.CacheControl = "no-store";
        return File(System.Text.Encoding.UTF8.GetBytes(QrCodes.Svg(urls.Profile(profile.PublicToken), 10)), "image/svg+xml", $"joignable-{profile.ShortCode}.svg");
    }
}
