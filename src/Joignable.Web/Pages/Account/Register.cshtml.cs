using System.ComponentModel.DataAnnotations;
using Joignable.Application.Abstractions;
using Joignable.Application.Invites;
using Joignable.Application.Users;
using Joignable.Domain.Enums;
using Joignable.Web.Account;
using Joignable.Web.Infrastructure;
using Joignable.Web.Legal;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace Joignable.Web.Pages.Account;

/// <summary>
/// Inscription du titulaire (écran 1, JOI-014). Rien n’est créé avant la preuve WhatsApp : le formulaire
/// attend dans un cookie chiffré, lié à la vérification.
/// </summary>
[EnableRateLimiting(RateLimits.VerificationStart)]
public sealed class RegisterModel(
    IPhoneNormalizer phoneNormalizer,
    RegistrationService registration,
    PilotInviteService invites,
    PendingVerificationCookie pendingCookie,
    LegalDocuments legal,
    IOptionsSnapshot<FeatureOptions> features) : PageModel
{
    [BindProperty]
    [Display(Name = "Code d’invitation")]
    public string? InviteCode { get; set; }

    [BindProperty]
    [Required(ErrorMessage = "Indiquez votre numéro de téléphone.")]
    [Display(Name = "Numéro")]
    public string? Phone { get; set; }

    [BindProperty]
    [Required(ErrorMessage = "Indiquez votre prénom.")]
    [StringLength(Domain.Profiles.Profile.NameMaxLength, ErrorMessage = "{1} caractères au plus.")]
    [Display(Name = "Prénom")]
    public string? FirstName { get; set; }

    [BindProperty]
    [Required(ErrorMessage = "Indiquez votre nom.")]
    [StringLength(Domain.Profiles.Profile.NameMaxLength, ErrorMessage = "{1} caractères au plus.")]
    [Display(Name = "Nom")]
    public string? LastName { get; set; }

    [BindProperty]
    [Required(ErrorMessage = "Indiquez votre ville.")]
    [StringLength(Domain.Profiles.Profile.NameMaxLength, ErrorMessage = "{1} caractères au plus.")]
    [Display(Name = "Ville")]
    public string? City { get; set; } = "Yaoundé";

    [BindProperty]
    [EmailAddress(ErrorMessage = "Cette adresse e-mail n’est pas valide.")]
    [StringLength(254)]
    [Display(Name = "E-mail")]
    public string? Email { get; set; }

    [BindProperty]
    public bool ShowFirstName { get; set; }

    [BindProperty]
    public bool AcceptTerms { get; set; }

    [BindProperty]
    public int TermsVersion { get; set; }

    [BindProperty]
    public int PrivacyVersion { get; set; }

    public bool InviteRequired => !features.Value.RegistrationOpen;

    public LegalDocument Terms => legal.Get(ConsentDocumentKind.Terms);

    public LegalDocument Privacy => legal.Get(ConsentDocumentKind.Privacy);

    public IActionResult OnGet()
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return LocalRedirect("/");
        }

        TermsVersion = Terms.Version;
        PrivacyVersion = Privacy.Version;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (!AcceptTerms)
        {
            ModelState.AddModelError(nameof(AcceptTerms), "Acceptez les conditions d’utilisation et la politique de confidentialité pour continuer.");
        }

        if (InviteRequired && !await invites.IsValidAsync(InviteCode, cancellationToken))
        {
            ModelState.AddModelError(nameof(InviteCode), "Ce code d’invitation n’est pas valable (inconnu, déjà utilisé ou expiré).");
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

        // Numéro déjà inscrit ou non : même parcours, la réponse ne vient qu’après la preuve WhatsApp.
        var started = await registration.StartAsync(phone, cancellationToken);
        if (started is null)
        {
            ModelState.AddModelError(nameof(Phone), "Trop de demandes pour ce numéro. Réessayez dans une heure.");
            return Page();
        }

        var draft = new RegistrationDraft(
            phone, FirstName!, LastName!, City!, string.IsNullOrWhiteSpace(Email) ? null : Email.Trim(), ShowFirstName,
            InviteCode, TermsVersion, PrivacyVersion);
        pendingCookie.Write(Response, new PendingVerification(
            started.Verification.Id, VerificationPurpose.Register, started.Code, started.Verification.ExpiresAt, draft, phone));
        return RedirectToPage("/Account/VerifyRegistration");
    }
}
