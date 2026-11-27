using Joignable.Application.Relations;
using Joignable.Domain.Enums;
using Joignable.Domain.Relations;
using Joignable.Web.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Joignable.Web.Pages.Relations;

/// <summary>Modifier le lien et la priorité, renvoyer l’invitation ou retirer un proche (JOI-025).</summary>
public sealed class EditModel(RelationService relations) : PageModel
{
    public Relation? Relation { get; private set; }

    public int Count { get; private set; }

    [BindProperty]
    public RelationKind Kind { get; set; }

    [BindProperty]
    public int Priority { get; set; }

    public async Task<IActionResult> OnGetAsync(Guid id, CancellationToken cancellationToken)
    {
        if (!await LoadAsync(id, cancellationToken))
        {
            return NotFound();
        }

        Kind = Relation!.Kind;
        Priority = Relation.Priority;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(Guid id, CancellationToken cancellationToken) =>
        await relations.UpdateAsync(User.Id(), id, Kind, Priority, cancellationToken) ? Redirect("/proches") : NotFound();

    public async Task<IActionResult> OnPostWithdrawAsync(Guid id, CancellationToken cancellationToken) =>
        await relations.WithdrawByHolderAsync(User.Id(), id, cancellationToken) ? Redirect("/proches") : NotFound();

    private async Task<bool> LoadAsync(Guid id, CancellationToken cancellationToken)
    {
        Relation = await relations.FindOwnedAsync(User.Id(), id, cancellationToken);
        Count = (await relations.ListAsync(User.Id(), cancellationToken)).Relations.Count;
        return Relation is not null;
    }
}
