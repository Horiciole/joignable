using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Joignable.Web.Pages;

[ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
[IgnoreAntiforgeryToken]
public sealed class ErrorModel : PageModel
{
    public string Title { get; private set; } = "Une erreur est survenue";
    public string Message { get; private set; } = "Réessayez dans un instant. Si le problème continue, signalez-le-nous.";
    public string? RequestId { get; private set; }

    public void OnGet(int? code)
    {
        switch (code)
        {
            case 404:
                Title = "Page introuvable";
                Message = "Cette page n’existe pas ou n’est plus disponible.";
                break;
            case 403:
                Title = "Accès refusé";
                Message = "Vous n’avez pas accès à cette page.";
                break;
            case 429:
                Title = "Trop de tentatives";
                Message = "Patientez quelques minutes avant de réessayer.";
                break;
            default:
                RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier;
                break;
        }
    }
}
