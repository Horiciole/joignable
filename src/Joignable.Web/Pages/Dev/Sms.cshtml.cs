using Joignable.Application.Abstractions;
using Joignable.Infrastructure.Messaging;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Options;

namespace Joignable.Web.Pages.Dev;

/// <summary>
/// Boîte de réception du fournisseur SMS simulé (JOI-018) et envoi d’un SMS de test par le fournisseur configuré
/// (Twilio, Vonage, Infobip : docs/integrations/whatsapp-et-sms.md), en développement uniquement.
/// </summary>
public sealed class SmsModel(IWebHostEnvironment environment, SimulatedSmsSender simulated, ISmsSender sender, IPhoneNormalizer phones, IOptions<SmsProviderOptions> options)
    : PageModel
{
    public IReadOnlyList<SimulatedSms> Messages { get; private set; } = [];

    public string Provider => options.Value.Provider;

    [BindProperty]
    public string? To { get; set; }

    public string? Result { get; private set; }

    public bool Failed { get; private set; }

    public IActionResult OnGet()
    {
        if (!environment.IsDevelopment())
        {
            return NotFound();
        }

        Response.Headers.CacheControl = "no-store";
        Messages = simulated.Messages;
        return Page();
    }

    public async Task<IActionResult> OnPostTestAsync(CancellationToken cancellationToken)
    {
        if (!environment.IsDevelopment())
        {
            return NotFound();
        }

        Response.Headers.CacheControl = "no-store";
        if (!phones.TryNormalize(To, out var e164))
        {
            (Failed, Result) = (true, "Numéro invalide.");
        }
        else
        {
            try
            {
                await sender.SendAsync(e164, "Joignable : SMS de test. Votre fournisseur SMS est bien configuré.", cancellationToken);
                Result = Provider == "None"
                    ? "Fournisseur « None » : rien n’est parti (voir le journal)."
                    : $"SMS remis à {Provider}.";
            }
            catch (HttpRequestException ex)
            {
                (Failed, Result) = (true, $"{Provider} a refusé l’envoi : {ex.Message} Vérifiez les identifiants, l’expéditeur et, en essai, que le numéro est vérifié chez le fournisseur.");
            }
        }

        Messages = simulated.Messages;
        return Page();
    }
}
