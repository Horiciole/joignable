using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Joignable.Web.Pages.Dev;

/// <summary>Vitrine des composants de la charte, servie en développement uniquement.</summary>
public sealed class ComposantsModel(IWebHostEnvironment environment) : PageModel
{
    public IActionResult OnGet() => environment.IsDevelopment() ? Page() : NotFound();
}
