using Joignable.Application.Relations;
using Joignable.Domain.Relations;
using Joignable.Web.Infrastructure;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Joignable.Web.Pages.Relations;

public sealed class IndexModel(RelationService relations) : PageModel
{
    public IReadOnlyList<Relation> Relations { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken cancellationToken) =>
        Relations = (await relations.ListAsync(User.Id(), cancellationToken)).Relations;
}
