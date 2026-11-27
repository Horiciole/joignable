using System.ComponentModel.DataAnnotations;
using Joignable.Application.Abstractions;
using Joignable.Application.Identity;
using Joignable.Domain.Enums;
using Joignable.Web.Account;
using Joignable.Web.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace Joignable.Web.Pages.Account;

/// <summary>Compte de demandeur (JOI-030) : preuve du numéro par WhatsApp, puis pièce d’identité.</summary>
[EnableRateLimiting(RateLimits.VerificationStart)]
public sealed class RequesterSignupModel(
    IPhoneNormalizer phoneNormalizer, RequesterSignupService signup, PendingVerificationCookie pendingCookie, IOptionsSnapshot<FeatureOptions> features) : PageModel
{
    [BindProperty, Required(ErrorMessage = "Indiquez votre numéro de téléphone."), Display(Name = "Numéro")]
    public string? Phone { get; set; }

    [BindProperty(SupportsGet = true, Name = "retour")]
    public string? ReturnUrl { get; set; }

    public bool Open => features.Value.RequesterSignupOpen;

    public IActionResult OnGet() =>
        User.Identity?.IsAuthenticated == true ? LocalRedirect($"/verification-identite?retour={Uri.EscapeDataString(LoginModel.SafeReturnUrl(ReturnUrl))}") : Page();

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (!Open)
        {
            return Page();
        }

        var phone = string.Empty;
        if (!string.IsNullOrEmpty(Phone) && !phoneNormalizer.TryNormalize(Phone, out phone))
        {
            ModelState.AddModelError(nameof(Phone), "Ce numéro n’est pas valide. Vérifiez l’indicatif et les chiffres.");
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        var started = await signup.StartAsync(phone, cancellationToken);
        if (started is null)
        {
            ModelState.AddModelError(nameof(Phone), "Trop de demandes pour ce numéro. Réessayez dans une heure.");
            return Page();
        }

        pendingCookie.Write(Response, new PendingVerification(
            started.Verification.Id, VerificationPurpose.RequesterPhone, started.Code, started.Verification.ExpiresAt, PhoneE164: phone));
        return RedirectToPage("/Account/VerifyRequester", new { retour = LoginModel.SafeReturnUrl(ReturnUrl) });
    }
}
