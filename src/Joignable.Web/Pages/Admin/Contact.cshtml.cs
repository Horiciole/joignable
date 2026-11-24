using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Joignable.Application.Audit;
using Joignable.Application.Outbox;
using Joignable.Application.Users;
using Joignable.Domain.Users;
using Joignable.Web.Account;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Joignable.Web.Pages.Admin;

/// <summary>Les trois seuls cas où le super administrateur lit une coordonnée en clair (cahier des charges §10).</summary>
public enum ContactViewReason { Requisition, UpheldReport, TechnicalIncident }

/// <summary>
/// Consultation journalisée des coordonnées d’un compte (spécifications §8) : second facteur de moins de
/// 15 minutes, motif obligatoire, ligne <c>AdminAuditLog</c> écrite avant tout déchiffrement. Un compte
/// par requête : aucun export en masse.
/// </summary>
[RequireRecentSecondFactor]
public sealed class ContactModel(
    IUserRepository users, UserContacts contacts, IAuditLog audit) : PageModel
{
    [BindProperty]
    [Required(ErrorMessage = "Choisissez le motif.")]
    public ContactViewReason? Reason { get; set; }

    [BindProperty]
    [Required(ErrorMessage = "Précisez la référence ou le contexte.")]
    [StringLength(500, MinimumLength = 10, ErrorMessage = "Entre 10 et 500 caractères.")]
    [Display(Name = "Référence ou contexte")]
    public string? Detail { get; set; }

    public User? Account { get; private set; }

    public string? Phone { get; private set; }

    public string? Email { get; private set; }

    public static string Label(ContactViewReason reason) => reason switch
    {
        ContactViewReason.Requisition => "Réquisition judiciaire",
        ContactViewReason.UpheldReport => "Signalement instruit",
        _ => "Incident technique",
    };

    public async Task<IActionResult> OnGetAsync(Guid id, CancellationToken cancellationToken)
    {
        Account = await users.FindByIdAsync(id, cancellationToken);
        return Account is null ? NotFound() : Page();
    }

    public async Task<IActionResult> OnPostAsync(Guid id, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        Account = await users.FindByIdAsync(id, cancellationToken);
        if (Account is null)
        {
            return NotFound();
        }

        if (OutboxWriter.LooksLikeContact(Detail))
        {
            ModelState.AddModelError(nameof(Detail), "Le motif ne doit contenir ni numéro ni adresse e-mail.");
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        // Journal d’abord : si l’écriture échoue, rien n’est déchiffré ni affiché.
        var adminId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        await audit.AppendAdminAsync(
            new AdminAuditRecord(adminId, "ContactViewed", "User", id.ToString(), $"{Reason} : {Detail!.Trim()}"),
            cancellationToken);

        Phone = contacts.ReadPhone(Account);
        Email = contacts.ReadEmail(Account);
        return Page();
    }
}
