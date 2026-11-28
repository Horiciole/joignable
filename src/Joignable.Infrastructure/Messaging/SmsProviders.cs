using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Joignable.Application.Abstractions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Joignable.Infrastructure.Messaging;

/// <summary>
/// Identifiants des fournisseurs SMS réels (section <c>Sms</c>, comme <c>Sms:Provider</c>). Les clés et jetons sont des
/// secrets : en production, fichiers de <c>deploy/secrets/</c> (voir docs/integrations/whatsapp-et-sms.md).
/// </summary>
public sealed class SmsProviderOptions
{
    public const string SectionName = "Sms";

    /// <summary><c>None</c>, <c>Simulated</c>, <c>Twilio</c>, <c>Vonage</c> ou <c>Infobip</c>.</summary>
    public string Provider { get; set; } = "None";

    /// <summary>Expéditeur affiché : numéro E.164 ou nom alphanumérique (11 caractères au plus) selon le fournisseur et le pays.</summary>
    public string Sender { get; set; } = "";

    /// <summary>Identifiant du compte : Account SID (Twilio), API key (Vonage) ; inutile pour Infobip.</summary>
    public string AccountId { get; set; } = "";

    /// <summary>Secret : Auth Token (Twilio), API secret (Vonage), clé d’API (Infobip). Secret de production <c>sms_secret</c>.</summary>
    public string Secret { get; set; } = "";

    /// <summary>Infobip : URL de base propre au compte, par exemple <c>https://xxxxx.api.infobip.com</c>.</summary>
    public string BaseUrl { get; set; } = "";

    /// <summary>Twilio, facultatif : service de messagerie (<c>MG…</c>) à utiliser à la place de <see cref="Sender"/>.</summary>
    public string MessagingServiceSid { get; set; } = "";
}

/// <summary>Vérifie au démarrage que le fournisseur choisi a ses identifiants.</summary>
public sealed class SmsProviderOptionsValidator : IValidateOptions<SmsProviderOptions>
{
    public ValidateOptionsResult Validate(string? name, SmsProviderOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        string[] missing = options.Provider switch
        {
            "None" or "Simulated" => [],
            "Twilio" => Missing(
                ("Sms:AccountId", options.AccountId),
                ("Sms:Secret", options.Secret),
                ("Sms:Sender ou Sms:MessagingServiceSid", options.Sender + options.MessagingServiceSid)),
            "Vonage" => Missing(("Sms:AccountId", options.AccountId), ("Sms:Secret", options.Secret), ("Sms:Sender", options.Sender)),
            "Infobip" => Missing(("Sms:BaseUrl", options.BaseUrl), ("Sms:Secret", options.Secret)),
            _ => [$"Sms:Provider inconnu « {options.Provider} » (None, Simulated, Twilio, Vonage ou Infobip)"],
        };

        return missing.Length == 0
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail($"Fournisseur SMS {options.Provider} : réglage manquant : {string.Join(", ", missing)}.");
    }

    private static string[] Missing(params (string Key, string Value)[] values) =>
        [.. values.Where(v => string.IsNullOrWhiteSpace(v.Value)).Select(v => v.Key)];
}

/// <summary>Base commune : un seul essai, erreur levée si le fournisseur refuse (le repli SMS répond « échec d’envoi »).</summary>
public abstract partial class HttpSmsSender(HttpClient http, ILogger logger) : ISmsSender
{
    protected HttpClient Http => http;

    public async Task SendAsync(string e164, string message, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(e164);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        using var request = BuildRequest(e164, message);
        using var response = await http.SendAsync(request, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode || !Accepted(body))
        {
            // Jamais le numéro ni le texte dans le journal : le code de statut seulement.
            LogRejected(logger, GetType().Name, (int)response.StatusCode);
            throw new HttpRequestException($"Le fournisseur SMS a refusé le message (HTTP {(int)response.StatusCode}).");
        }

        LogSent(logger, GetType().Name, message.Length);
    }

    protected abstract HttpRequestMessage BuildRequest(string e164, string message);

    /// <summary>Certains fournisseurs répondent 200 avec une erreur dans le corps.</summary>
    protected virtual bool Accepted(string body) => true;

    protected static string Digits(string e164) => e164.TrimStart('+');

    [LoggerMessage(Level = LogLevel.Information, Message = "SMS remis à {Provider}, {Length} caractères")]
    private static partial void LogSent(ILogger logger, string provider, int length);

    [LoggerMessage(Level = LogLevel.Warning, Message = "SMS refusé par {Provider} (HTTP {Status})")]
    private static partial void LogRejected(ILogger logger, string provider, int status);
}

/// <summary>Twilio Programmable Messaging : <c>POST /2010-04-01/Accounts/{sid}/Messages.json</c>, authentification Basic.</summary>
public sealed class TwilioSmsSender(HttpClient http, IOptions<SmsProviderOptions> options, ILogger<TwilioSmsSender> logger)
    : HttpSmsSender(http, logger)
{
    private readonly SmsProviderOptions _o = options.Value;

    protected override HttpRequestMessage BuildRequest(string e164, string message)
    {
        var form = new List<KeyValuePair<string, string>> { new("To", e164), new("Body", message) };
        form.Add(string.IsNullOrWhiteSpace(_o.MessagingServiceSid)
            ? new("From", _o.Sender)
            : new("MessagingServiceSid", _o.MessagingServiceSid));
        var request = new HttpRequestMessage(HttpMethod.Post, new Uri($"https://api.twilio.com/2010-04-01/Accounts/{Uri.EscapeDataString(_o.AccountId)}/Messages.json"))
        {
            Content = new FormUrlEncodedContent(form),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($"{_o.AccountId}:{_o.Secret}")));
        return request;
    }
}

/// <summary>Vonage SMS API : <c>POST https://rest.nexmo.com/sms/json</c> ; statut « 0 » pour chaque partie envoyée.</summary>
public sealed class VonageSmsSender(HttpClient http, IOptions<SmsProviderOptions> options, ILogger<VonageSmsSender> logger)
    : HttpSmsSender(http, logger)
{
    private readonly SmsProviderOptions _o = options.Value;

    protected override HttpRequestMessage BuildRequest(string e164, string message) =>
        new(HttpMethod.Post, new Uri("https://rest.nexmo.com/sms/json"))
        {
            Content = new FormUrlEncodedContent(
            [
                new("api_key", _o.AccountId),
                new("api_secret", _o.Secret),
                new("from", _o.Sender),
                new("to", Digits(e164)),
                new("text", message),
                new("type", "unicode"),
            ]),
        };

    protected override bool Accepted(string body)
    {
        using var json = JsonDocument.Parse(body);
        return json.RootElement.TryGetProperty("messages", out var messages)
            && messages.GetArrayLength() > 0
            && messages.EnumerateArray().All(m => m.TryGetProperty("status", out var s) && s.GetString() == "0");
    }
}

/// <summary>Infobip SMS API v3 : <c>POST {base}/sms/3/messages</c>, en-tête <c>Authorization: App {clé}</c>.</summary>
public sealed class InfobipSmsSender(HttpClient http, IOptions<SmsProviderOptions> options, ILogger<InfobipSmsSender> logger)
    : HttpSmsSender(http, logger)
{
    private readonly SmsProviderOptions _o = options.Value;

    protected override HttpRequestMessage BuildRequest(string e164, string message)
    {
        var body = new
        {
            messages = new[]
            {
                new
                {
                    sender = string.IsNullOrWhiteSpace(_o.Sender) ? "InfoSMS" : _o.Sender,
                    destinations = new[] { new { to = Digits(e164) } },
                    content = new { text = message },
                },
            },
        };
        var request = new HttpRequestMessage(HttpMethod.Post, new Uri(new Uri(_o.BaseUrl.TrimEnd('/') + "/"), "sms/3/messages"))
        {
            Content = JsonContent.Create(body),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("App", _o.Secret);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        return request;
    }
}
