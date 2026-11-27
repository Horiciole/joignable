using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Joignable.Application.Relations;
using Joignable.Application.Users;
using Joignable.Domain.Relations;
using Joignable.Web.Account;
using Joignable.Web.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Joignable.Web.Pages.Settings;

/// <summary>Réglages et droits des personnes (JOI-026).</summary>
public sealed class IndexModel(
    ProfileService profiles,
    IUserRepository users,
    UserContacts contacts,
    IRelationRepository relationRepository,
    IProfileRepository profileRepository,
    RelationService relations,
    Joignable.Application.Users.EmailVerificationService emailVerification) : PageModel
{
    public const string DeleteConfirmation = "SUPPRIMER";

    private static readonly JsonSerializerOptions ExportJson = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        // Fichier téléchargé, pas inséré dans une page : accents et « + » restent lisibles.
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    [BindProperty]
    public bool ShowFirstName { get; set; }

    [BindProperty, EmailAddress(ErrorMessage = "Cette adresse e-mail n’est pas valide."), StringLength(254), Display(Name = "Adresse e-mail")]
    public string? Email { get; set; }

    public bool EmailVerified { get; private set; }

    [BindProperty]
    public string? Confirmation { get; set; }

    [TempData]
    public string? Message { get; set; }

    /// <summary>Titulaires dont l’utilisateur est lui-même le proche (avec un compte).</summary>
    public IReadOnlyList<(Relation Relation, string HolderName)> ContactOf { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        await LoadAsync(cancellationToken);
        return Page();
    }

    public async Task<IActionResult> OnPostPreferencesAsync(CancellationToken cancellationToken)
    {
        await profiles.SetShowFirstNameAsync(User.Id(), ShowFirstName, cancellationToken);
        Message = "Préférence enregistrée.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostEmailAsync(CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            await LoadAsync(cancellationToken, keepEmail: true);
            return Page();
        }

        var result = await emailVerification.ChangeEmailAsync(User.Id(), Email, cancellationToken);
        Message = result switch
        {
            EmailChangeResult.VerificationSent => "Un lien de vérification vient de partir à cette adresse. Il est valable 24 heures.",
            EmailChangeResult.Removed => "Adresse e-mail retirée : vous ne serez plus prévenu par e-mail.",
            EmailChangeResult.Taken => "Cette adresse est déjà utilisée par un autre compte.",
            _ => "Adresse inchangée.",
        };
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostResendAsync(CancellationToken cancellationToken)
    {
        Message = await emailVerification.ResendAsync(User.Id(), cancellationToken)
            ? "Un nouveau lien de vérification vient de partir."
            : "Aucune adresse à vérifier.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnGetExportAsync(CancellationToken cancellationToken)
    {
        var export = await profiles.ExportAsync(User.Id(), cancellationToken);
        if (export is null)
        {
            return NotFound();
        }

        Response.Headers.CacheControl = "no-store";
        var json = JsonSerializer.SerializeToUtf8Bytes(export, ExportJson);
        return File(json, "application/json", "joignable-mes-donnees.json");
    }

    public async Task<IActionResult> OnPostDeleteAsync(CancellationToken cancellationToken)
    {
        if (!string.Equals(Confirmation?.Trim(), DeleteConfirmation, StringComparison.Ordinal))
        {
            await LoadAsync(cancellationToken);
            ModelState.AddModelError(nameof(Confirmation), $"Tapez {DeleteConfirmation} pour confirmer.");
            return Page();
        }

        await profiles.DeleteAsync(User.Id(), cancellationToken);
        await SessionSignIn.SignOutAsync(HttpContext);
        return LocalRedirect("/?supprime=1");
    }

    public async Task<IActionResult> OnPostLeaveAsync(Guid relationId, CancellationToken cancellationToken)
    {
        await relations.WithdrawByAccountAsync(User.Id(), relationId, cancellationToken);
        Message = "Vous ne faites plus partie de ses contacts.";
        return RedirectToPage();
    }

    private async Task LoadAsync(CancellationToken cancellationToken, bool keepEmail = false)
    {
        var user = await users.FindByIdAsync(User.Id(), cancellationToken);
        var profile = await profiles.FindAsync(User.Id(), cancellationToken);
        ShowFirstName = profile?.ShowFirstName ?? false;
        if (!keepEmail)
        {
            Email = user is null ? null : contacts.ReadEmail(user);
        }

        EmailVerified = user?.EmailVerifiedAt is not null;
        var list = new List<(Relation, string)>();
        foreach (var relation in await relationRepository.ListForAccountAsync(User.Id(), cancellationToken))
        {
            if (await profileRepository.FindAsync(relation.ProfileId, cancellationToken) is { } holder)
            {
                list.Add((relation, $"{holder.FirstName} {holder.LastName}"));
            }
        }

        ContactOf = list;
    }
}
