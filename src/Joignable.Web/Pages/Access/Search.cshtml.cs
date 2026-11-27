using Joignable.Application.Access;
using Joignable.Web.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Joignable.Web.Pages.Access;

/// <summary>Recherche d’un profil par nom (JOI-032), réservée aux demandeurs vérifiés (politique du dossier).</summary>
public sealed class SearchModel(ProfileSearchService search) : PageModel
{
    [BindProperty]
    public string? LastName { get; set; }

    [BindProperty]
    public string? FirstName { get; set; }

    [BindProperty]
    public string? City { get; set; }

    public SearchOutcome? Outcome { get; private set; }

    public IReadOnlyList<Domain.Profiles.Profile> Results { get; private set; } = [];

    public void OnGet()
    {
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        (Outcome, Results) = await search.SearchAsync(User.Id(), LastName, FirstName, City, cancellationToken);
        return Page();
    }
}
