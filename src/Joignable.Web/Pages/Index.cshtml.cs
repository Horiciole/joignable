using Joignable.Web.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Options;

namespace Joignable.Web.Pages;

public sealed class IndexModel(IOptionsSnapshot<FeatureOptions> features) : PageModel
{
    public bool RegistrationOpen => features.Value.RegistrationOpen;

    /// <summary>Le titulaire connecté arrive sur « Mon profil ».</summary>
    public IActionResult OnGet() =>
        User.IsInRole(nameof(Domain.Enums.UserRole.Holder)) ? LocalRedirect("/profil") : Page();
}
