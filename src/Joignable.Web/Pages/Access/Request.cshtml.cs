using Joignable.Application.Access;
using Joignable.Application.Identity;
using Joignable.Domain.Access;
using Joignable.Domain.Enums;
using Joignable.Web.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Joignable.Web.Pages.Access;

/// <summary>
/// Écran 7 « Demande » puis écran 8 « Contact prioritaire » (JOI-033, JOI-034). Le numéro n’apparaît que dans la
/// réponse au formulaire (<c>no-store</c>), jamais dans une URL ; chaque contact montré est d’abord journalisé.
/// </summary>
[AllowAnonymous]
public sealed class RequestModel(AccessService access, IdentityService identities) : PageModel
{
    [BindProperty]
    public AccessReason? Reason { get; set; }

    [BindProperty]
    public string? ReasonText { get; set; }

    [BindProperty]
    public bool Oath { get; set; }

    [BindProperty]
    public bool DidNotAnswer { get; set; }

    public string HolderName { get; private set; } = string.Empty;

    public string Token { get; private set; } = string.Empty;

    public AccessResult? Result { get; private set; }

    public static IReadOnlyList<AccessReason> Reasons { get; } = [AccessReason.Unreachable, AccessReason.Medical, AccessReason.Accident, AccessReason.Other];

    public async Task<IActionResult> OnGetAsync(string token, CancellationToken cancellationToken) =>
        await GateAsync(token, cancellationToken) ?? Page();

    public async Task<IActionResult> OnPostAsync(string token, CancellationToken cancellationToken)
    {
        if (await GateAsync(token, cancellationToken) is { } gate)
        {
            return gate;
        }

        Response.Headers.CacheControl = "no-store";
        Result = await access.RequestAsync(User.Id(), token, Reason, ReasonText, Oath, Ip, Device, cancellationToken);
        return Result is null ? NotFound() : Page();
    }

    /// <summary>« Il ne répond pas » : contact suivant, après confirmation.</summary>
    public async Task<IActionResult> OnPostNextAsync(string token, Guid requestId, CancellationToken cancellationToken)
    {
        if (await GateAsync(token, cancellationToken) is { } gate)
        {
            return gate;
        }

        Response.Headers.CacheControl = "no-store";
        Result = await access.NextAsync(User.Id(), requestId, DidNotAnswer, Ip, Device, cancellationToken);
        return Result is null ? NotFound() : Page();
    }

    public static string DenyMessage(DenyReason reason) => reason switch
    {
        DenyReason.IdentityRequired => "Votre identité doit d’abord être vérifiée.",
        DenyReason.AccountSuspended => "Votre compte est suspendu : vous ne pouvez pas faire de demande.",
        DenyReason.InvalidRequest => "Choisissez un motif, expliquez la situation si vous choisissez « Autre », et cochez la déclaration sur l’honneur.",
        DenyReason.QuotaExceeded => "Vous avez atteint le nombre de demandes autorisées pour le moment. Réessayez plus tard ; la modération en est informée.",
        DenyReason.NoContact => "Aucun proche n’a encore confirmé pour ce profil : il n’y a personne à joindre par Joignable.",
        DenyReason.ContactLimitReached => $"Vous avez vu le nombre maximal de contacts pour cette demande ({AccessService.MaxContactsPerRequest}).",
        _ => "Demande refusée.",
    };

    private string? Ip => HttpContext.Connection.RemoteIpAddress?.ToString();

    private string? Device => Request.Headers.UserAgent.ToString() is { Length: > 0 } ua ? ua[..Math.Min(ua.Length, 300)] : null;

    /// <summary>Profil existant, demandeur connecté et identité approuvée ; sinon la bonne étape.</summary>
    private async Task<IActionResult?> GateAsync(string token, CancellationToken cancellationToken)
    {
        var profile = await access.FindProfileAsync(token, cancellationToken);
        if (profile is null)
        {
            return NotFound();
        }

        Token = profile.PublicToken;
        HolderName = AccessService.HolderName(profile);
        if (User.Identity?.IsAuthenticated != true)
        {
            return Redirect($"/demandeur?retour={Uri.EscapeDataString($"/demande/{token}")}");
        }

        return await identities.IsApprovedAsync(User.Id(), cancellationToken)
            ? null
            : Redirect($"/verification-identite?retour={Uri.EscapeDataString($"/demande/{token}")}");
    }
}
