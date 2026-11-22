using System.Net;
using System.Text;
using System.Text.Json;
using Joignable.Application.Verifications;
using Joignable.Domain.Enums;
using Joignable.Domain.Verifications;
using Joignable.Infrastructure.WhatsApp;
using Microsoft.Extensions.DependencyInjection;
using Serilog.Core;
using Serilog.Events;

namespace Joignable.Web.IntegrationTests;

/// <summary>Webhook WhatsApp entrant (JOI-012).</summary>
[Collection(WebFixtureGroup.Name)]
public sealed class WhatsAppWebhookTests(JoignableFactory factory)
{
    private static int _sequence = Random.Shared.Next(0, 4_000_000);

    // Numéros fictifs de la plage camerounaise, uniques par test.
    private static string NewPhone() => $"+23767{Interlocked.Increment(ref _sequence):D7}";

    private static string NewMessageId() => "wamid." + Guid.NewGuid().ToString("N");

    private HttpClient Client() => factory.CreateClient(new() { AllowAutoRedirect = false });

    private async Task<StartedVerification> StartAsync(string phone, VerificationPurpose purpose = VerificationPurpose.Register)
    {
        _ = factory.Server;
        await using var scope = factory.Services.CreateAsyncScope();
        var started = await scope.ServiceProvider.GetRequiredService<VerificationService>()
            .StartAsync(purpose, Guid.CreateVersion7(), phone);
        return Assert.IsType<StartedVerification>(started);
    }

    private async Task<Verification> ReloadAsync(Guid id)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var verification = await scope.ServiceProvider.GetRequiredService<IVerificationRepository>().FindByIdAsync(id);
        return Assert.IsType<Verification>(verification);
    }

    internal static byte[] Payload(string fromE164, string text, string messageId) =>
        JsonSerializer.SerializeToUtf8Bytes(new
        {
            @object = "whatsapp_business_account",
            entry = new[]
            {
                new
                {
                    id = "0",
                    changes = new[]
                    {
                        new
                        {
                            field = "messages",
                            value = new
                            {
                                messaging_product = "whatsapp",
                                metadata = new { display_phone_number = "237600000000", phone_number_id = "0" },
                                messages = new[]
                                {
                                    new
                                    {
                                        from = fromE164.TrimStart('+'),
                                        id = messageId,
                                        timestamp = "0",
                                        type = "text",
                                        text = new { body = text },
                                    },
                                },
                            },
                        },
                    },
                },
            },
        });

    private static Task<HttpResponseMessage> PostAsync(HttpClient client, byte[] body, string? signature)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, WhatsAppWebhookPath) { Content = new ByteArrayContent(body) };
        request.Content.Headers.ContentType = new("application/json");
        if (signature is not null)
        {
            request.Headers.TryAddWithoutValidation(WhatsAppSignature.HeaderName, signature);
        }

        return client.SendAsync(request);
    }

    private static Task<HttpResponseMessage> PostSignedAsync(HttpClient client, byte[] body) =>
        PostAsync(client, body, WhatsAppSignature.Compute(body, JoignableFactory.WhatsAppAppSecret));

    private const string WhatsAppWebhookPath = "/webhooks/whatsapp";

    [Fact]
    public async Task BonCode_DepuisLeBonNumero_VerifieLaVerification()
    {
        var phone = NewPhone();
        var started = await StartAsync(phone);
        var messageId = NewMessageId();

        var response = await PostSignedAsync(Client(),
            Payload(phone, $"Joignable : mon code est {VerificationCode.Format(started.Code)}", messageId));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var verification = await ReloadAsync(started.Verification.Id);
        Assert.Equal(VerificationStatus.Verified, verification.Status);
        Assert.Equal(messageId, verification.ProviderMessageId);
        Assert.NotNull(verification.VerifiedAt);
    }

    [Fact]
    public async Task SignatureInvalide_401EtRienNEstModifie()
    {
        var phone = NewPhone();
        var started = await StartAsync(phone);
        var body = Payload(phone, started.Code, NewMessageId());

        var response = await PostAsync(Client(), body, WhatsAppSignature.Compute(body, "mauvais-secret"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(VerificationStatus.Pending, (await ReloadAsync(started.Verification.Id)).Status);
        Assert.Empty(await response.Content.ReadAsByteArrayAsync());
    }

    [Fact]
    public async Task SignatureAbsente_401()
    {
        var phone = NewPhone();
        var started = await StartAsync(phone);

        var response = await PostAsync(Client(), Payload(phone, started.Code, NewMessageId()), signature: null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(VerificationStatus.Pending, (await ReloadAsync(started.Verification.Id)).Status);
    }

    [Fact]
    public async Task CorpsModifieApresSignature_401()
    {
        var phone = NewPhone();
        var started = await StartAsync(phone);
        var signed = Payload(NewPhone(), started.Code, NewMessageId());
        var tampered = Payload(phone, started.Code, NewMessageId());

        var response = await PostAsync(Client(), tampered, WhatsAppSignature.Compute(signed, JoignableFactory.WhatsAppAppSecret));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(VerificationStatus.Pending, (await ReloadAsync(started.Verification.Id)).Status);
    }

    [Fact]
    public async Task CorpsTropGros_401MemeSigne()
    {
        var body = Encoding.UTF8.GetBytes("{\"x\":\"" + new string('a', WhatsAppWebhookMaxBytes) + "\"}");

        var response = await PostSignedAsync(Client(), body);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private const int WhatsAppWebhookMaxBytes = 256 * 1024;

    [Fact]
    public async Task MessageRejoue_TraiteUneSeuleFois()
    {
        var phone = NewPhone();
        var started = await StartAsync(phone);
        var messageId = NewMessageId();
        var body = Payload(phone, started.Code, messageId);
        var client = Client();

        var responses = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => PostSignedAsync(client, body)));
        var replay = await PostSignedAsync(client, body);

        Assert.All(responses.Append(replay), r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        var verification = await ReloadAsync(started.Verification.Id);
        Assert.Equal(VerificationStatus.Verified, verification.Status);
        Assert.Equal(messageId, verification.ProviderMessageId);
        Assert.Equal(0, verification.Attempts);
    }

    [Fact]
    public async Task BonCode_DepuisUnAutreNumero_EstIgnore()
    {
        var started = await StartAsync(NewPhone());

        var response = await PostSignedAsync(Client(), Payload(NewPhone(), started.Code, NewMessageId()));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var verification = await ReloadAsync(started.Verification.Id);
        Assert.Equal(VerificationStatus.Pending, verification.Status);
        Assert.Equal(0, verification.Attempts);
    }

    [Fact]
    public async Task MauvaisCode_DepuisLeBonNumero_CompteUnEssaiPuisEchoueAuCinquieme()
    {
        var phone = NewPhone();
        var started = await StartAsync(phone);
        var client = Client();

        var response = await PostSignedAsync(client, Payload(phone, "ZZZZ-ZZZZ", NewMessageId()));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, (await ReloadAsync(started.Verification.Id)).Attempts);

        for (var i = 0; i < Verification.MaxAttempts - 1; i++)
        {
            await PostSignedAsync(client, Payload(phone, "ZZZZ-ZZZZ", NewMessageId()));
        }

        Assert.Equal(VerificationStatus.Failed, (await ReloadAsync(started.Verification.Id)).Status);

        // Le bon code n’y peut plus rien.
        await PostSignedAsync(client, Payload(phone, started.Code, NewMessageId()));
        Assert.Equal(VerificationStatus.Failed, (await ReloadAsync(started.Verification.Id)).Status);
    }

    [Fact]
    public async Task EffetDeLUsage_EstApplique()
    {
        var effect = new RecordingEffect();
        await using var app = factory.WithWebHostBuilder(b =>
            b.ConfigureServices(s => s.AddSingleton<IVerificationEffect>(effect)));
        var phone = NewPhone();
        var started = await StartAsync(phone, VerificationPurpose.Login);

        await PostSignedAsync(app.CreateClient(), Payload(phone, started.Code, NewMessageId()));

        Assert.Equal(started.Verification.Id, Assert.Single(effect.Applied));
    }

    [Fact]
    public async Task Journaux_NeContiennentNiNumeroNiTexte()
    {
        var sink = new CapturingSink();
        await using var app = factory.WithWebHostBuilder(b =>
            b.ConfigureServices(s => s.AddSingleton<ILogEventSink>(sink)));
        var phone = NewPhone();
        var started = await StartAsync(phone);
        var messageId = NewMessageId();
        var client = app.CreateClient();

        await PostSignedAsync(client, Payload(phone, "texte confidentiel " + started.Code, messageId));
        await PostSignedAsync(client, Payload(NewPhone(), "autre texte confidentiel", NewMessageId()));
        await PostAsync(client, Payload(phone, "texte confidentiel", NewMessageId()), "sha256=00");

        var logs = sink.Rendered();
        Assert.Contains(messageId, logs, StringComparison.Ordinal);
        Assert.DoesNotContain(phone.TrimStart('+'), logs, StringComparison.Ordinal);
        Assert.DoesNotContain(phone[4..], logs, StringComparison.Ordinal);
        Assert.DoesNotContain("confidentiel", logs, StringComparison.Ordinal);
        Assert.DoesNotContain(started.Code, logs, StringComparison.Ordinal);
    }

    [Fact]
    public async Task VerificationDuWebhook_RenvoieLeDefiSiLeJetonCorrespond()
    {
        var client = Client();

        var ok = await client.GetAsync(new Uri(
            $"{WhatsAppWebhookPath}?hub.mode=subscribe&hub.verify_token={JoignableFactory.WhatsAppVerifyToken}&hub.challenge=1158201444",
            UriKind.Relative));
        var ko = await client.GetAsync(new Uri(
            $"{WhatsAppWebhookPath}?hub.mode=subscribe&hub.verify_token=faux&hub.challenge=1158201444", UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.Equal("1158201444", await ok.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Forbidden, ko.StatusCode);
    }

    [Fact]
    public async Task PlafondParNumero_CinqVerificationsParHeure()
    {
        var phone = NewPhone();
        for (var i = 0; i < VerificationService.MaxPerPhonePerHour; i++)
        {
            await StartAsync(phone);
        }

        await using var scope = factory.Services.CreateAsyncScope();
        Assert.Null(await scope.ServiceProvider.GetRequiredService<VerificationService>()
            .StartAsync(VerificationPurpose.Register, null, phone));
    }

    private sealed class RecordingEffect : IVerificationEffect
    {
        public List<Guid> Applied { get; } = [];

        public VerificationPurpose Purpose => VerificationPurpose.Login;

        public Task ApplyAsync(Verification verification, CancellationToken cancellationToken)
        {
            lock (Applied)
            {
                Applied.Add(verification.Id);
            }

            return Task.CompletedTask;
        }
    }

    private sealed class CapturingSink : ILogEventSink
    {
        private readonly List<string> _lines = [];

        public void Emit(LogEvent logEvent)
        {
            var writer = new StringWriter();
            logEvent.RenderMessage(writer, System.Globalization.CultureInfo.InvariantCulture);
            foreach (var property in logEvent.Properties)
            {
                writer.Write($" {property.Key}={property.Value}");
            }

            lock (_lines)
            {
                _lines.Add(writer.ToString());
            }
        }

        public string Rendered()
        {
            lock (_lines)
            {
                return string.Join('\n', _lines);
            }
        }
    }
}
