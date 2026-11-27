using Joignable.Application.Relations;
using Joignable.Domain.Enums;
using Joignable.Web.Account;
using Joignable.Web.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;

namespace Joignable.Web.Pages.Invitation;

/// <summary>
/// Écran 5 : invitation du proche (JOI-024, JOI-025). Accepter (preuve WhatsApp depuis le numéro déclaré), refuser,
/// changer de mode ou se retirer. Jeton inconnu, expiré ou déjà refusé : 404.
/// </summary>
[EnableRateLimiting(RateLimits.PublicToken)]
public sealed class IndexModel(RelationService relations, RelationContacts contacts, PendingVerificationCookie pendingCookie) : PageModel
{
    public InvitationView? Invitation { get; private set; }

    [BindProperty]
    public RelationMode Mode { get; set; } = RelationMode.Direct;

    [BindProperty]
    public bool Consent { get; set; }

    public string? Error { get; private set; }

    public string? Done { get; private set; }

    public async Task<IActionResult> OnGetAsync(string token, CancellationToken cancellationToken)
    {
        Invitation = await relations.FindInvitationAsync(token, cancellationToken);
        if (Invitation is null)
        {
            return NotFound();
        }

        Mode = Invitation.Relation.Mode;
        return Page();
    }

    public async Task<IActionResult> OnPostAcceptAsync(string token, CancellationToken cancellationToken)
    {
        Invitation = await relations.FindInvitationAsync(token, cancellationToken);
        if (Invitation is null)
        {
            return NotFound();
        }

        if (!Consent)
        {
            Error = "Cochez la case pour accepter d’être contacté.";
            return Page();
        }

        if (Mode == RelationMode.Relay && !Invitation.ProximityHasAccount)
        {
            Error = "Le mode « par l’application » demande un compte Joignable à ce numéro. Choisissez l’accès direct, ou créez d’abord votre compte.";
            return Page();
        }

        var started = await relations.StartAcceptanceAsync(token, Mode, cancellationToken);
        if (started is null)
        {
            Error = "Trop de demandes pour ce numéro. Réessayez dans une heure.";
            return Page();
        }

        pendingCookie.Write(Response, new PendingVerification(
            started.Verification.Id, VerificationPurpose.Relation, started.Code, started.Verification.ExpiresAt,
            PhoneE164: contacts.ReadPhone(Invitation.Relation)));
        return RedirectToPage("/Invitation/Verify");
    }

    public async Task<IActionResult> OnPostRefuseAsync(string token, CancellationToken cancellationToken)
    {
        if (!await relations.RefuseAsync(token, cancellationToken))
        {
            return NotFound();
        }

        Done = "Vous avez refusé. Vos coordonnées ont été effacées.";
        return Page();
    }

    public async Task<IActionResult> OnPostWithdrawAsync(string token, CancellationToken cancellationToken)
    {
        if (!await relations.WithdrawByTokenAsync(token, cancellationToken))
        {
            return NotFound();
        }

        Done = "Vous ne faites plus partie de ses contacts. Vos coordonnées ont été effacées.";
        return Page();
    }
}
