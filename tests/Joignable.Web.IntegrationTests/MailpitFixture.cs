using System.Net.Http.Json;
using System.Text.Json.Serialization;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;

namespace Joignable.Web.IntegrationTests;

/// <summary>Serveur SMTP de capture Mailpit, jetable (Testcontainers), avec son API de lecture.</summary>
public sealed class MailpitFixture : IAsyncLifetime
{
    private readonly IContainer _container = new ContainerBuilder("axllent/mailpit:v1.27")
        .WithPortBinding(1025, assignRandomHostPort: true)
        .WithPortBinding(8025, assignRandomHostPort: true)
        .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(r => r.ForPort(8025).ForPath("/livez")))
        .Build();

    private static readonly HttpClient Http = new();
    private Uri? _api;

    public string Host => _container.Hostname;

    public int SmtpPort => _container.GetMappedPublicPort(1025);

    private Uri Api(string pathAndQuery) =>
        new(_api ?? throw new InvalidOperationException("Mailpit n’est pas démarré."), pathAndQuery);

    public async Task InitializeAsync()
    {
        await _container.StartAsync();
        _api = new Uri($"http://{_container.Hostname}:{_container.GetMappedPublicPort(8025)}");
    }

    public async Task DisposeAsync()
    {
        await _container.DisposeAsync();
    }

    /// <summary>Messages reçus pour ce destinataire, le plus récent d’abord.</summary>
    public async Task<IReadOnlyList<MailpitSummary>> MessagesToAsync(string recipient)
    {
        var list = await Http.GetFromJsonAsync<MailpitList>(
            Api($"/api/v1/search?query={Uri.EscapeDataString("to:" + recipient)}"));
        return list?.Messages ?? [];
    }

    public async Task<MailpitMessage> MessageAsync(string id) =>
        await Http.GetFromJsonAsync<MailpitMessage>(Api($"/api/v1/message/{id}"))
        ?? throw new InvalidOperationException("Message introuvable.");

    /// <summary>Attend qu’au moins <paramref name="count"/> messages soient arrivés pour ce destinataire.</summary>
    public async Task<IReadOnlyList<MailpitSummary>> WaitForAsync(string recipient, int count = 1, int timeoutSeconds = 30)
    {
        var deadline = DateTime.UtcNow.AddSeconds(timeoutSeconds);
        while (true)
        {
            var messages = await MessagesToAsync(recipient);
            if (messages.Count >= count || DateTime.UtcNow > deadline)
            {
                return messages;
            }

            await Task.Delay(200);
        }
    }

    public sealed record MailpitList([property: JsonPropertyName("messages")] IReadOnlyList<MailpitSummary> Messages);

    public sealed record MailpitSummary(
        [property: JsonPropertyName("ID")] string Id,
        [property: JsonPropertyName("Subject")] string Subject);

    public sealed record MailpitAddress([property: JsonPropertyName("Address")] string Address);

    public sealed record MailpitMessage(
        [property: JsonPropertyName("ID")] string Id,
        [property: JsonPropertyName("From")] MailpitAddress From,
        [property: JsonPropertyName("Subject")] string Subject,
        [property: JsonPropertyName("Text")] string Text,
        [property: JsonPropertyName("HTML")] string Html);
}
