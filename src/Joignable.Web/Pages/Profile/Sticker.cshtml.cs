using Joignable.Application.Users;
using Joignable.Web.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Joignable.Web.Pages.Profile;

/// <summary>Écran 9 : autocollant imprimable 80 × 50 mm (JOI-021).</summary>
public sealed class StickerModel(ProfileService profiles, PublicUrls urls) : PageModel
{
    public string DisplayCode { get; private set; } = string.Empty;

    public string FirstName { get; private set; } = string.Empty;

    public string QrDataUri { get; private set; } = string.Empty;

    public string Host => urls.Host;

    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        var profile = await profiles.FindAsync(User.Id(), cancellationToken);
        if (profile is null)
        {
            return NotFound();
        }

        DisplayCode = profile.DisplayCode;
        FirstName = profile.ShowFirstName ? profile.FirstName : string.Empty;
        QrDataUri = QrCodes.DataUri(urls.Profile(profile.PublicToken));
        return Page();
    }
}
