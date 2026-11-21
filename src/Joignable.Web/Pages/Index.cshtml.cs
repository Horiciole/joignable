using Joignable.Web.Infrastructure;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Options;

namespace Joignable.Web.Pages;

public sealed class IndexModel(IOptionsSnapshot<FeatureOptions> features) : PageModel
{
    public bool RegistrationOpen => features.Value.RegistrationOpen;

    public void OnGet()
    {
    }
}
