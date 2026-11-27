using System.ComponentModel.DataAnnotations;
using Joignable.Application.Identity;
using Joignable.Domain.Identity;
using Joignable.Web.Infrastructure;
using Joignable.Web.Pages.Account;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Joignable.Web.Pages.Identity;

/// <summary>Envoi de la pièce d’identité et du selfie (JOI-030), et statut de la vérification.</summary>
[Authorize]
[RequestSizeLimit(12 * 1024 * 1024)]
public sealed class SubmitModel(IdentityService identities) : PageModel
{
    [BindProperty(SupportsGet = true, Name = "retour")]
    public string? ReturnUrl { get; set; }

    [BindProperty, Required(ErrorMessage = "Indiquez votre prénom, comme sur la pièce."), StringLength(80), Display(Name = "Prénom")]
    public string? FirstName { get; set; }

    [BindProperty, Required(ErrorMessage = "Indiquez votre nom, comme sur la pièce."), StringLength(80), Display(Name = "Nom")]
    public string? LastName { get; set; }

    [BindProperty, Required(ErrorMessage = "Ajoutez la photo de votre pièce d’identité."), Display(Name = "Pièce d’identité (photo)")]
    public IFormFile? Document { get; set; }

    [BindProperty, Required(ErrorMessage = "Ajoutez un selfie."), Display(Name = "Selfie de contrôle")]
    public IFormFile? Selfie { get; set; }

    public IdentityCheck? Latest { get; private set; }

    public async Task OnGetAsync(CancellationToken cancellationToken) => Latest = await identities.LatestAsync(User.Id(), cancellationToken);

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        Latest = await identities.LatestAsync(User.Id(), cancellationToken);
        if (!ModelState.IsValid)
        {
            return Page();
        }

        var result = await identities.SubmitAsync(User.Id(), FirstName!, LastName!, await ReadAsync(Document!, cancellationToken), await ReadAsync(Selfie!, cancellationToken), cancellationToken);
        switch (result)
        {
            case IdentitySubmitResult.Submitted:
                return RedirectToPage(new { retour = LoginModel.SafeReturnUrl(ReturnUrl) });
            case IdentitySubmitResult.TooLarge:
                ModelState.AddModelError(string.Empty, "Chaque photo doit faire 5 Mo au plus.");
                break;
            case IdentitySubmitResult.InvalidImage:
                ModelState.AddModelError(string.Empty, "Les photos doivent être des images JPEG ou PNG.");
                break;
            default:
                return RedirectToPage(new { retour = LoginModel.SafeReturnUrl(ReturnUrl) });
        }

        return Page();
    }

    private static async Task<byte[]> ReadAsync(IFormFile file, CancellationToken cancellationToken)
    {
        if (file.Length > IdentityService.MaxBytes)
        {
            return new byte[IdentityService.MaxBytes + 1];
        }

        using var stream = new MemoryStream();
        await file.CopyToAsync(stream, cancellationToken);
        return stream.ToArray();
    }
}
