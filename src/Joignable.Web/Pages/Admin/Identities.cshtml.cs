using Joignable.Application.Identity;
using Joignable.Domain.Identity;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Joignable.Web.Pages.Admin;

/// <summary>File de vérification des identités, par ancienneté (JOI-031).</summary>
public sealed class IdentitiesModel(IdentityService identities) : PageModel
{
    public IReadOnlyList<IdentityCheck> Checks { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken cancellationToken) => Checks = await identities.ListSubmittedAsync(cancellationToken);
}
