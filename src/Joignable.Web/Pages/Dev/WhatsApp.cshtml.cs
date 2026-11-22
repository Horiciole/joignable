using System.ComponentModel.DataAnnotations;
using System.Net.Http.Headers;
using Joignable.Application.Abstractions;
using Joignable.Application.Verifications;
using Joignable.Domain.Enums;
using Joignable.Infrastructure.WhatsApp;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Options;

namespace Joignable.Web.Pages.Dev;

/// <summary>
/// Simulateur de WhatsApp (JOI-013), servi en développement uniquement : envoie au webhook de
/// l’application un message signé comme le ferait Meta, et peut ouvrir une vérification de test.
/// </summary>
public sealed class WhatsAppModel(
    IWebHostEnvironment environment,
    IHttpClientFactory httpClients,
    IOptionsSnapshot<WhatsAppOptions> options,
    IPhoneNormalizer phoneNormalizer,
    VerificationService verifications) : PageModel
{
    [BindProperty]
    [Required(ErrorMessage = "Indiquez le numéro de l’expéditeur.")]
    [Display(Name = "Numéro de l’expéditeur")]
    public string From { get; set; } = "+237 6";

    [BindProperty]
    [Display(Name = "Texte du message")]
    public string? Text { get; set; }

    [BindProperty]
    public VerificationPurpose Purpose { get; set; } = VerificationPurpose.Register;

    /// <summary>Issue de la dernière action (page de développement : pas de redirection, le formulaire reste rempli).</summary>
    public string? Result { get; private set; }

    public IActionResult OnGet() => environment.IsDevelopment() ? Page() : NotFound();

    /// <summary>Ouvre une vérification pour ce numéro et pré-remplit le texte avec son code.</summary>
    public async Task<IActionResult> OnPostStartAsync(CancellationToken cancellationToken)
    {
        if (!environment.IsDevelopment())
        {
            return NotFound();
        }

        if (!phoneNormalizer.TryNormalize(From, out var phone))
        {
            ModelState.AddModelError(nameof(From), "Numéro invalide.");
            return Page();
        }

        var started = await verifications.StartAsync(Purpose, subjectId: null, phone, cancellationToken);
        if (started is null)
        {
            ModelState.AddModelError(nameof(From), "Plafond atteint : 5 vérifications par heure pour ce numéro.");
            return Page();
        }

        ModelState.Clear();
        Text = $"Joignable : mon code est {VerificationCode.Format(started.Code)}";
        Result = $"Vérification {started.Verification.Id} ouverte ({Purpose}), valable 30 minutes.";
        return Page();
    }

    /// <summary>Envoie le message signé au webhook, par HTTP, comme Meta.</summary>
    public async Task<IActionResult> OnPostSendAsync(CancellationToken cancellationToken)
    {
        if (!environment.IsDevelopment())
        {
            return NotFound();
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        if (!phoneNormalizer.TryNormalize(From, out var phone))
        {
            ModelState.AddModelError(nameof(From), "Numéro invalide.");
            return Page();
        }

        var secret = options.Value.AppSecret;
        if (string.IsNullOrEmpty(secret))
        {
            ModelState.AddModelError(string.Empty, "WhatsApp:AppSecret n’est pas configuré.");
            return Page();
        }

        var messageId = "wamid.sim." + Guid.NewGuid().ToString("N");
        var body = WhatsAppPayload.BuildTextMessage(phone, Text ?? string.Empty, messageId, options.Value.PhoneNumberId is { Length: > 0 } id ? id : "0");
        using var content = new ByteArrayContent(body);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        content.Headers.Add(WhatsAppSignature.HeaderName, WhatsAppSignature.Compute(body, secret));

        var client = httpClients.CreateClient();
        var url = new Uri($"{Request.Scheme}://{Request.Host}/webhooks/whatsapp");
        using var response = await client.PostAsync(url, content, cancellationToken);

        Result = $"Message {messageId} envoyé : réponse {(int)response.StatusCode}.";
        return Page();
    }
}
