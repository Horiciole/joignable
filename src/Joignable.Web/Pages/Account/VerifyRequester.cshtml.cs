using Joignable.Application.Identity;
using Joignable.Application.Verifications;
using Joignable.Domain.Enums;
using Joignable.Web.Account;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Joignable.Web.Pages.Account;

/// <summary>Attente du message WhatsApp du futur demandeur, puis session et envoi de la pièce d’identité.</summary>
public sealed class VerifyRequesterModel(
    RequesterSignupService signup, VerificationService verifications, PendingVerificationCookie pendingCookie,
    SessionSignIn sessions, WhatsAppLink whatsApp, SmsFallback sms) : PageModel
{
    [BindProperty(SupportsGet = true, Name = "retour")]
    public string? ReturnUrl { get; set; }

    public string Code { get; private set; } = string.Empty;

    public string? WhatsAppUrl { get; private set; }

    public string? Problem { get; private set; }

    public bool Ended { get; private set; }

    public bool SmsMode { get; private set; }

    public bool SmsAvailable { get; private set; }

    public IActionResult OnGet()
    {
        var pending = pendingCookie.Read(Request, VerificationPurpose.RequesterPhone);
        if (pending is null)
        {
            return RedirectToPage("/Account/RequesterSignup");
        }

        Show(pending);
        return Page();
    }

    public async Task<IActionResult> OnGetStatutAsync(CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var pending = pendingCookie.Read(Request, VerificationPurpose.RequesterPhone);
        var status = pending is null ? null : await verifications.StatusAsync(pending.VerificationId, VerificationPurpose.RequesterPhone, cancellationToken);
        return new JsonResult(new { status = status switch { VerificationStatus.Pending => "pending", VerificationStatus.Verified => "verified", _ => "ended" } });
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        var pending = pendingCookie.Read(Request, VerificationPurpose.RequesterPhone);
        if (pending?.PhoneE164 is null)
        {
            return RedirectToPage("/Account/RequesterSignup");
        }

        Show(pending);
        var (state, user) = await signup.CompleteAsync(pending.VerificationId, pending.PhoneE164, cancellationToken);
        switch (state)
        {
            case RequesterSignupState.Succeeded:
                PendingVerificationCookie.Delete(Response);
                await sessions.SignInAsync(HttpContext, user!);
                return LocalRedirect($"/verification-identite?retour={Uri.EscapeDataString(LoginModel.SafeReturnUrl(ReturnUrl))}");
            case RequesterSignupState.Pending:
                Problem = "Nous n’avons pas encore reçu votre message. Envoyez-le depuis WhatsApp, sans le modifier, puis réessayez.";
                return Page();
            default:
                PendingVerificationCookie.Delete(Response);
                Ended = true;
                Problem = state == RequesterSignupState.Refused ? "Ce compte est suspendu." : "Cette vérification a expiré ou n’est plus valable. Recommencez.";
                return Page();
        }
    }

    public async Task<IActionResult> OnPostSmsAsync(CancellationToken cancellationToken)
    {
        var pending = pendingCookie.Read(Request, VerificationPurpose.RequesterPhone);
        if (pending is null)
        {
            return RedirectToPage("/Account/RequesterSignup");
        }

        var (message, next) = await sms.StartAsync(Response, pending, cancellationToken);
        Show(next);
        Problem = message;
        return Page();
    }

    public async Task<IActionResult> OnPostSmsCodeAsync(string? smsCode, CancellationToken cancellationToken)
    {
        var pending = pendingCookie.Read(Request, VerificationPurpose.RequesterPhone);
        if (pending is null)
        {
            return RedirectToPage("/Account/RequesterSignup");
        }

        if (await sms.VerifyAsync(pending, smsCode, cancellationToken) == SmsCodeResult.Verified)
        {
            return await OnPostAsync(cancellationToken);
        }

        Show(pending);
        Problem = "Code incorrect ou expiré.";
        return Page();
    }

    private void Show(PendingVerification pending)
    {
        Code = pending.Code;
        WhatsAppUrl = whatsApp.For(pending.Code);
        SmsMode = pending.Sms;
        SmsAvailable = sms.Enabled && pending.PhoneE164 is not null;
    }
}
