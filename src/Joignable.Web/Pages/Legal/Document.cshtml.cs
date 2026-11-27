using Joignable.Web.Legal;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Joignable.Web.Pages.Legal;

/// <summary>CGU, politique de confidentialité et consentement du proche, rendus depuis <c>Legal/*.md</c>.</summary>
public sealed class DocumentModel(LegalDocuments documents) : PageModel
{
    public LegalDocument Document { get; private set; } = null!;

    public IActionResult OnGet(string slug)
    {
        var document = documents.FindBySlug(slug);
        if (document is null)
        {
            return NotFound();
        }

        Document = document;
        return Page();
    }
}
