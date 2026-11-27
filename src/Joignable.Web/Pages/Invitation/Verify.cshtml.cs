using Joignable.Application.Verifications;
using Joignable.Domain.Enums;
using Joignable.Web.Account;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Joignable.Web.Pages.Invitation;

/// <summary>Attente du message WhatsApp du proche ; la validation elle-même se fait à la réception du message (webhook).</summary>
public sealed class VerifyModel(VerificationService verifications, PendingVerificationCookie pendingCookie, WhatsAppLink whatsApp) : PageModel
{
    public string Code { get; private set; } = string.Empty;

    public string? WhatsAppUrl { get; private set; }

    public string? Problem { get; private set; }

    public bool Confirmed { get; private set; }

    public bool Ended { get; private set; }

    public IActionResult OnGet()
    {
        var pending = pendingCookie.Read(Request, VerificationPurpose.Relation);
        if (pending is null)
        {
            return NotFound();
        }

        Code = pending.Code;
        WhatsAppUrl = whatsApp.For(pending.Code);
        return Page();
    }

    public async Task<IActionResult> OnGetStatutAsync(CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var pending = pendingCookie.Read(Request, VerificationPurpose.Relation);
        var status = pending is null ? null : await verifications.StatusAsync(pending.VerificationId, VerificationPurpose.Relation, cancellationToken);
        return new JsonResult(new { status = status switch { VerificationStatus.Pending => "pending", VerificationStatus.Verified => "verified", _ => "ended" } });
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        var pending = pendingCookie.Read(Request, VerificationPurpose.Relation);
        if (pending is null)
        {
            return NotFound();
        }

        Code = pending.Code;
        WhatsAppUrl = whatsApp.For(pending.Code);
        switch (await verifications.StatusAsync(pending.VerificationId, VerificationPurpose.Relation, cancellationToken))
        {
            case VerificationStatus.Verified:
                PendingVerificationCookie.Delete(Response);
                Confirmed = true;
                break;
            case VerificationStatus.Pending:
                Problem = "Nous n’avons pas encore reçu votre message. Envoyez-le depuis WhatsApp, sans le modifier, puis réessayez.";
                break;
            default:
                PendingVerificationCookie.Delete(Response);
                Ended = true;
                Problem = "Cette vérification a expiré ou a échoué. Rouvrez le lien d’invitation pour recommencer.";
                break;
        }

        return Page();
    }
}
