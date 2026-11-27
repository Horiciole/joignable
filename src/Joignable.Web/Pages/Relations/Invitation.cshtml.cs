using Joignable.Application.Relations;
using Joignable.Application.Users;
using Joignable.Domain.Relations;
using Joignable.Web.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Joignable.Web.Pages.Relations;

/// <summary>
/// Envoi de l’invitation par le titulaire lui-même, depuis son WhatsApp (JOI-023). Le message ne contient que
/// le prénom du titulaire et le lien ; le jeton n’est montré qu’une fois (il n’est gardé qu’en empreinte).
/// </summary>
public sealed class InvitationModel(RelationService relations, RelationContacts contacts, ProfileService profiles, PublicUrls urls) : PageModel
{
    public const string TokenKey = "invite-token";

    public Relation? Relation { get; private set; }

    public string? WhatsAppUrl { get; private set; }

    public string? InviteUrl { get; private set; }

    public async Task<IActionResult> OnGetAsync(Guid id, CancellationToken cancellationToken)
    {
        Relation = await relations.FindOwnedAsync(User.Id(), id, cancellationToken);
        if (Relation is null)
        {
            return NotFound();
        }

        if (TempData[TokenKey] is string token)
        {
            var holder = await profiles.FindAsync(User.Id(), cancellationToken);
            InviteUrl = urls.Invitation(token);
            WhatsAppUrl = $"https://wa.me/{new string(contacts.ReadPhone(Relation)!.Where(char.IsAsciiDigit).ToArray())}?text={Uri.EscapeDataString(Message(holder!.FirstName, InviteUrl))}";
        }

        return Page();
    }

    /// <summary>Nouveau lien (l’ancien cesse de marcher).</summary>
    public async Task<IActionResult> OnPostAsync(Guid id, CancellationToken cancellationToken)
    {
        var token = await relations.ResendInviteAsync(User.Id(), id, cancellationToken);
        if (token is null)
        {
            return NotFound();
        }

        TempData[TokenKey] = token;
        return RedirectToPage(new { id });
    }

    public static string Message(string holderFirstName, string inviteUrl) =>
        $"Bonjour, c’est {holderFirstName}. Je voudrais t’ajouter comme contact à prévenir en cas d’urgence sur Joignable. Tu peux accepter ou refuser ici : {inviteUrl}";
}
