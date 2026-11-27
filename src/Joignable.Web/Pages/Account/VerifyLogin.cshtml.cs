using Joignable.Application.Users;
using Joignable.Domain.Enums;
using Joignable.Web.Account;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Joignable.Web.Pages.Account;

/// <summary>
/// Page d’attente du message WhatsApp (spécifications §6, étape 3). Avec JavaScript, elle interroge
/// <c>/connexion/verifier/statut</c> toutes les 3 secondes ; sans, le bouton « J’ai envoyé le message » suffit.
/// </summary>
public sealed class VerifyLoginModel(
    LoginService login, PendingVerificationCookie pendingCookie, SessionSignIn sessions, WhatsAppLink whatsApp, SmsFallback sms,
    Joignable.Application.Consents.ConsentService consents) : PageModel
{
    [BindProperty(SupportsGet = true, Name = "retour")]
    public string? ReturnUrl { get; set; }

    public string Code { get; private set; } = string.Empty;

    public string Message { get; private set; } = string.Empty;

    public string? WhatsAppUrl { get; private set; }

    /// <summary>Explication à afficher après « J’ai envoyé le message », s’il y a lieu.</summary>
    public string? Problem { get; private set; }

    /// <summary>Vrai si la vérification est terminée sans session : on propose de recommencer.</summary>
    public bool Ended { get; private set; }

    public IActionResult OnGet()
    {
        var pending = pendingCookie.Read(Request, VerificationPurpose.Login);
        if (pending is null)
        {
            return RedirectToPage("/Account/Login");
        }

        Show(pending);
        return Page();
    }

    /// <summary>État pour l’interrogation en JavaScript : <c>pending</c>, <c>verified</c> ou <c>ended</c>.</summary>
    public async Task<IActionResult> OnGetStatutAsync(CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var pending = pendingCookie.Read(Request, VerificationPurpose.Login);
        var status = pending is null ? null : await login.StatusAsync(pending.VerificationId, cancellationToken);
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
        var pending = pendingCookie.Read(Request, VerificationPurpose.Login);
        if (pending is null)
        {
            return RedirectToPage("/Account/Login");
        }

        var result = await login.CompleteAsync(pending.VerificationId, cancellationToken);
        switch (result.State)
        {
            case LoginState.Succeeded:
                PendingVerificationCookie.Delete(Response);
                await sessions.SignInAsync(HttpContext, result.User!);
                // Titulaire ou demandeur : nouvelle version des CGU ou de la confidentialité à accepter (JOI-011).
                if ((result.User!.HasRole(Joignable.Domain.Enums.UserRole.Holder) || result.User.HasRole(Joignable.Domain.Enums.UserRole.Requester))
                    && (await consents.MissingAsync(result.User.Id, cancellationToken)).Count > 0)
                {
                    return RedirectToPage("/Legal/Accept", new { retour = LoginModel.SafeReturnUrl(ReturnUrl) });
                }

                return LocalRedirect(LoginModel.SafeReturnUrl(ReturnUrl));

            case LoginState.Pending:
                Show(pending);
                Problem = "Nous n’avons pas encore reçu votre message. Envoyez-le depuis WhatsApp, sans le modifier, puis réessayez.";
                return Page();

            default:
                PendingVerificationCookie.Delete(Response);
                Show(pending);
                Ended = true;
                Problem = result.State switch
                {
                    LoginState.NoAccount => "Aucun compte n’est associé à ce numéro. Vous pouvez créer votre profil.",
                    LoginState.Refused => "Ce compte est suspendu. Contactez l’équipe de Joignable si vous pensez qu’il s’agit d’une erreur.",
                    _ => "Cette vérification a expiré ou n’est plus valable. Recommencez la connexion.",
                };
                return Page();
        }
    }

    private void Show(PendingVerification pending)
    {
        Code = pending.Code;
        Message = WhatsAppLink.Message(pending.Code);
        WhatsAppUrl = whatsApp.For(pending.Code);
        SmsMode = pending.Sms;
        SmsAvailable = sms.Enabled && pending.PhoneE164 is not null;
    }

    public bool SmsMode { get; private set; }

    public bool SmsAvailable { get; private set; }

    /// <summary>« Pas de WhatsApp ? » : bascule vers un code par SMS (JOI-018).</summary>
    public async Task<IActionResult> OnPostSmsAsync(CancellationToken cancellationToken)
    {
        var pending = pendingCookie.Read(Request, VerificationPurpose.Login);
        if (pending is null)
        {
            return RedirectToPage("/Account/Login");
        }

        var (message, next) = await sms.StartAsync(Response, pending, cancellationToken);
        Show(next);
        Problem = message;
        return Page();
    }

    public async Task<IActionResult> OnPostSmsCodeAsync(string? smsCode, CancellationToken cancellationToken)
    {
        var pending = pendingCookie.Read(Request, VerificationPurpose.Login);
        if (pending is null)
        {
            return RedirectToPage("/Account/Login");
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
