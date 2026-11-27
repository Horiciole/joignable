using Joignable.Application.Users;
using Joignable.Application.Verifications;
using Joignable.Domain.Enums;
using Joignable.Web.Account;
using Joignable.Web.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Joignable.Web.Pages.Account;

/// <summary>Attente du message WhatsApp de l’inscription, puis création du compte (JOI-014).</summary>
public sealed class VerifyRegistrationModel(
    RegistrationService registration,
    VerificationService verifications,
    PendingVerificationCookie pendingCookie,
    SessionSignIn sessions,
    WhatsAppLink whatsApp,
    SmsFallback sms,
    IOptionsSnapshot<FeatureOptions> features) : PageModel
{
    public string Code { get; private set; } = string.Empty;

    public string? WhatsAppUrl { get; private set; }

    public string? Problem { get; private set; }

    public bool Ended { get; private set; }

    /// <summary>Le numéro a déjà un compte : on propose la connexion.</summary>
    public bool AlreadyRegistered { get; private set; }

    public IActionResult OnGet()
    {
        var pending = pendingCookie.Read(Request, VerificationPurpose.Register);
        if (pending?.Registration is null)
        {
            return RedirectToPage("/Account/Register");
        }

        Show(pending);
        return Page();
    }

    public async Task<IActionResult> OnGetStatutAsync(CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var pending = pendingCookie.Read(Request, VerificationPurpose.Register);
        var status = pending is null ? null : await verifications.StatusAsync(pending.VerificationId, VerificationPurpose.Register, cancellationToken);
        return new JsonResult(new
        {
            status = status switch
            {
                VerificationStatus.Pending => "pending",
                VerificationStatus.Verified => "verified",
                _ => "ended",
            },
        });
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        var pending = pendingCookie.Read(Request, VerificationPurpose.Register);
        if (pending?.Registration is null)
        {
            return RedirectToPage("/Account/Register");
        }

        RegistrationResult result;
        try
        {
            result = await registration.CompleteAsync(pending.VerificationId, pending.Registration, !features.Value.RegistrationOpen, cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Deux inscriptions simultanées du même numéro : l’autre a gagné.
            result = new RegistrationResult(RegistrationState.AlreadyRegistered);
        }

        Show(pending);
        switch (result.State)
        {
            case RegistrationState.Succeeded:
                PendingVerificationCookie.Delete(Response);
                await sessions.SignInAsync(HttpContext, result.User!);
                return LocalRedirect("/");

            case RegistrationState.Pending:
                Problem = "Nous n’avons pas encore reçu votre message. Envoyez-le depuis WhatsApp, sans le modifier, puis réessayez.";
                return Page();

            default:
                PendingVerificationCookie.Delete(Response);
                Ended = true;
                AlreadyRegistered = result.State == RegistrationState.AlreadyRegistered;
                Problem = result.State switch
                {
                    RegistrationState.AlreadyRegistered => "Ce numéro a déjà un compte. Connectez-vous avec ce numéro.",
                    RegistrationState.InvalidInvite => "Ce code d’invitation n’est plus valable (il vient peut-être d’être utilisé). Demandez-en un autre.",
                    RegistrationState.OutdatedTerms => "Les conditions d’utilisation ont changé pendant votre inscription. Recommencez pour lire la nouvelle version.",
                    RegistrationState.EmailTaken => "Cette adresse e-mail est déjà utilisée par un autre compte. Recommencez avec une autre adresse, ou sans adresse.",
                    _ => "Cette vérification a expiré ou n’est plus valable. Recommencez l’inscription.",
                };
                return Page();
        }
    }

    private void Show(PendingVerification pending)
    {
        Code = pending.Code;
        WhatsAppUrl = whatsApp.For(pending.Code);
        SmsMode = pending.Sms;
        SmsAvailable = sms.Enabled && pending.PhoneE164 is not null;
    }

    public bool SmsMode { get; private set; }

    public bool SmsAvailable { get; private set; }

    /// <summary>« Pas de WhatsApp ? » : bascule vers un code par SMS (JOI-018).</summary>
    public async Task<IActionResult> OnPostSmsAsync(CancellationToken cancellationToken)
    {
        var pending = pendingCookie.Read(Request, VerificationPurpose.Register);
        if (pending is null)
        {
            return RedirectToPage("/Account/Register");
        }

        var (message, next) = await sms.StartAsync(Response, pending, cancellationToken);
        Show(next);
        Problem = message;
        return Page();
    }

    public async Task<IActionResult> OnPostSmsCodeAsync(string? smsCode, CancellationToken cancellationToken)
    {
        var pending = pendingCookie.Read(Request, VerificationPurpose.Register);
        if (pending is null)
        {
            return RedirectToPage("/Account/Register");
        }

        var result = await sms.VerifyAsync(pending, smsCode, cancellationToken);
        if (result == Joignable.Application.Verifications.SmsCodeResult.Verified)
        {
            return await OnPostAsync(cancellationToken);
        }

        Show(pending);
        Problem = result == Joignable.Application.Verifications.SmsCodeResult.Wrong
            ? "Code incorrect. Vérifiez le SMS et réessayez."
            : "Ce code a expiré ou a été refusé trop de fois. Recommencez.";
        return Page();
    }
}
