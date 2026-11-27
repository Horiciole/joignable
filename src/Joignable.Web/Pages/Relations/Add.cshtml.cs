using System.ComponentModel.DataAnnotations;
using Joignable.Application.Abstractions;
using Joignable.Application.Relations;
using Joignable.Domain.Enums;
using Joignable.Web.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Joignable.Web.Pages.Relations;

/// <summary>Écran 3 « Ajouter un proche » (JOI-023).</summary>
public sealed class AddModel(RelationService relations, IPhoneNormalizer phoneNormalizer) : PageModel
{
    [BindProperty, Required(ErrorMessage = "Indiquez son prénom."), StringLength(80), Display(Name = "Prénom")]
    public string? FirstName { get; set; }

    [BindProperty, Required(ErrorMessage = "Indiquez son nom."), StringLength(80), Display(Name = "Nom")]
    public string? LastName { get; set; }

    [BindProperty, Required(ErrorMessage = "Indiquez son numéro WhatsApp."), Display(Name = "Numéro WhatsApp")]
    public string? Phone { get; set; }

    [BindProperty, EmailAddress(ErrorMessage = "Cette adresse e-mail n’est pas valide."), StringLength(254), Display(Name = "E-mail (facultatif)")]
    public string? Email { get; set; }

    [BindProperty]
    public RelationKind Kind { get; set; } = RelationKind.Parent;

    [BindProperty]
    public PriorityChoice Priority { get; set; } = PriorityChoice.Last;

    public static IReadOnlyList<RelationKind> Kinds { get; } = [RelationKind.Parent, RelationKind.Spouse, RelationKind.Sibling, RelationKind.Child, RelationKind.Friend, RelationKind.Other];

    public void OnGet()
    {
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        var phone = string.Empty;
        if (!string.IsNullOrEmpty(Phone) && !phoneNormalizer.TryNormalize(Phone, out phone))
        {
            ModelState.AddModelError(nameof(Phone), "Ce numéro n’est pas valide. Vérifiez l’indicatif et les chiffres.");
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        var result = await relations.AddAsync(User.Id(),
            new NewRelation(FirstName!, LastName!, phone, string.IsNullOrWhiteSpace(Email) ? null : Email, Kind, Priority), cancellationToken);
        switch (result.Error)
        {
            case AddRelationError.None:
                TempData[InvitationModel.TokenKey] = result.InviteToken;
                return RedirectToPage("/Relations/Invitation", new { id = result.Relation!.Id });
            case AddRelationError.OwnNumber:
                ModelState.AddModelError(nameof(Phone), "C’est votre propre numéro : ajoutez celui d’un proche.");
                break;
            case AddRelationError.Duplicate:
                ModelState.AddModelError(nameof(Phone), "Ce proche est déjà dans votre liste.");
                break;
            case AddRelationError.TooMany:
                ModelState.AddModelError(string.Empty, $"Vous avez déjà {RelationService.MaxRelations} proches : retirez-en un pour en ajouter un autre.");
                break;
            default:
                return NotFound();
        }

        return Page();
    }
}
