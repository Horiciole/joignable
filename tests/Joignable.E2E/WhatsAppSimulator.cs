using System.Net.Http.Headers;
using Joignable.Infrastructure.WhatsApp;

namespace Joignable.E2E;

/// <summary>
/// Envoie au webhook de l’application lancée un message WhatsApp signé, comme Meta (JOI-013).
/// Secret : <c>JOIGNABLE_E2E_WHATSAPP_SECRET</c>, sinon celui d’<c>appsettings.Development.json</c>.
/// </summary>
public static class WhatsAppSimulator
{
    public const string SecretVariable = "JOIGNABLE_E2E_WHATSAPP_SECRET";
    private const string DevelopmentSecret = "dev-whatsapp-app-secret";

    public static async Task<HttpResponseMessage> SendAsync(string fromE164, string text, CancellationToken cancellationToken = default)
    {
        var secret = Environment.GetEnvironmentVariable(SecretVariable) is { Length: > 0 } s ? s : DevelopmentSecret;
        var body = WhatsAppPayload.BuildTextMessage(fromE164, text, "wamid.e2e." + Guid.NewGuid().ToString("N"));

        using var content = new ByteArrayContent(body);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        content.Headers.Add(WhatsAppSignature.HeaderName, WhatsAppSignature.Compute(body, secret));

        using var client = new HttpClient { BaseAddress = E2EFactAttribute.BaseUrl };
        return await client.PostAsync(new Uri("/webhooks/whatsapp", UriKind.Relative), content, cancellationToken);
    }
}
