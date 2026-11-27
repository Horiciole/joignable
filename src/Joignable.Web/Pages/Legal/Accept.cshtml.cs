using System.Security.Claims;
using Joignable.Application.Abstractions;
using Joignable.Application.Consents;
using Joignable.Domain.Enums;
using Joignable.Web.Legal;
using Joignable.Web.Pages.Account;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Joignable.Web.Pages.Legal;

/// <summary>
/// Acceptation des CGU et de la politique de confidentialité, demandée à la connexion quand une nouvelle
/// version a été publiée (JOI-011). Les versions envoyées sont celles affichées au moment du clic.
/// </summary>
[Authorize]
public sealed class AcceptModel(LegalDocuments documents, ConsentService consents, IUnitOfWork unitOfWork) : PageModel
{
    [BindProperty(SupportsGet = true, Name = "retour")]
    public string? ReturnUrl { get; set; }

    [BindProperty]
    public int TermsVersion { get; set; }

    [BindProperty]
    public int PrivacyVersion { get; set; }

    [BindProperty]
    public bool Accepted { get; set; }

    public LegalDocument Terms => documents.Get(ConsentDocumentKind.Terms);

    public LegalDocument Privacy => documents.Get(ConsentDocumentKind.Privacy);

    public string? Error { get; private set; }

    public void OnGet()
    {
        TermsVersion = Terms.Version;
        PrivacyVersion = Privacy.Version;
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (!Accepted)
        {
            Error = "Cochez la case pour accepter les conditions et continuer.";
            OnGet();
            return Page();
        }

        var userId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var terms = await consents.AcceptAsync(ConsentSubjectKind.Holder, userId, ConsentDocumentKind.Terms, TermsVersion, ConsentProof.Web, cancellationToken);
        var privacy = await consents.AcceptAsync(ConsentSubjectKind.Holder, userId, ConsentDocumentKind.Privacy, PrivacyVersion, ConsentProof.Web, cancellationToken);
        if (terms != ConsentOutcome.Recorded || privacy != ConsentOutcome.Recorded)
        {
            // Rien n’est enregistré : l’unité de travail n’est pas validée.
            Error = "Les textes ont changé pendant votre lecture. Relisez la nouvelle version, puis acceptez-la.";
            OnGet();
            return Page();
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return LocalRedirect(LoginModel.SafeReturnUrl(ReturnUrl));
    }
}
