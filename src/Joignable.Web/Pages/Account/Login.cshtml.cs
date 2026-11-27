using System.ComponentModel.DataAnnotations;
using Joignable.Application.Abstractions;
using Joignable.Application.Users;
using Joignable.Domain.Enums;
using Joignable.Web.Account;
using Joignable.Web.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;

namespace Joignable.Web.Pages.Account;

/// <summary>Connexion (spécifications §5) : on prouve la possession de son numéro par WhatsApp.</summary>
[EnableRateLimiting(RateLimits.VerificationStart)]
public sealed class LoginModel(
    IPhoneNormalizer phoneNormalizer, LoginService login, PendingVerificationCookie pendingCookie) : PageModel
{
    [BindProperty]
    [Required(ErrorMessage = "Indiquez votre numéro de téléphone.")]
    [Display(Name = "Numéro")]
    public string? Phone { get; set; }

    [BindProperty(SupportsGet = true, Name = "retour")]
    public string? ReturnUrl { get; set; }

    public IActionResult OnGet() =>
        User.Identity?.IsAuthenticated == true ? LocalRedirect(SafeReturnUrl(ReturnUrl)) : Page();

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return Page();
        }

        if (!phoneNormalizer.TryNormalize(Phone, out var phone))
        {
            ModelState.AddModelError(nameof(Phone), "Ce numéro n’est pas valide. Vérifiez l’indicatif et les chiffres.");
            return Page();
        }

        var started = await login.StartAsync(phone, cancellationToken);
        if (started is null)
        {
            ModelState.AddModelError(nameof(Phone), "Trop de demandes pour ce numéro. Réessayez dans une heure.");
            return Page();
        }

        pendingCookie.Write(Response, new PendingVerification(
            started.Verification.Id, VerificationPurpose.Login, started.Code, started.Verification.ExpiresAt, PhoneE164: phone));
        return RedirectToPage("/Account/VerifyLogin", new { retour = SafeReturnUrl(ReturnUrl) });
    }

    /// <summary>Seules les adresses locales sont suivies (pas de redirection ouverte).</summary>
    internal static string SafeReturnUrl(string? url) =>
        !string.IsNullOrEmpty(url) && url.StartsWith('/') && !url.StartsWith("//", StringComparison.Ordinal)
            && !url.StartsWith("/\\", StringComparison.Ordinal)
            ? url
            : "/";
}
