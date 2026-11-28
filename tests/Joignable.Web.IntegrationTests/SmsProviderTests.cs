using System.Net;
using System.Text;
using Joignable.Infrastructure.Messaging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Joignable.Web.IntegrationTests;

/// <summary>Connecteurs SMS réels (JOI-006) : forme des requêtes et lecture des réponses, sans réseau.</summary>
public sealed class SmsProviderTests
{
    private sealed class Recorder(HttpStatusCode status, string body) : HttpMessageHandler
    {
        public HttpRequestMessage? Request { get; private set; }

        public string? Content { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Request = request;
            Content = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        }
    }

    private static IOptions<SmsProviderOptions> Options(Action<SmsProviderOptions> configure)
    {
        var options = new SmsProviderOptions();
        configure(options);
        return Microsoft.Extensions.Options.Options.Create(options);
    }

    [Fact]
    public async Task Twilio_FormulaireEtAuthentificationBasic()
    {
        using var handler = new Recorder(HttpStatusCode.Created, """{"sid":"SM1","status":"queued"}""");
        using var http = new HttpClient(handler);
        var sender = new TwilioSmsSender(http, Options(o => { o.AccountId = "AC123"; o.Secret = "jeton"; o.Sender = "+15550001111"; }), NullLogger<TwilioSmsSender>.Instance);

        await sender.SendAsync("+237650000001", "Joignable : votre code est 123456.", CancellationToken.None);

        Assert.Equal("https://api.twilio.com/2010-04-01/Accounts/AC123/Messages.json", handler.Request!.RequestUri!.ToString());
        Assert.Equal("Basic", handler.Request.Headers.Authorization!.Scheme);
        Assert.Equal("AC123:jeton", Encoding.UTF8.GetString(Convert.FromBase64String(handler.Request.Headers.Authorization.Parameter!)));
        Assert.Contains("To=%2B237650000001", handler.Content, StringComparison.Ordinal);
        Assert.Contains("From=%2B15550001111", handler.Content, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Twilio_ServiceDeMessagerie_RemplaceLExpediteur()
    {
        using var handler = new Recorder(HttpStatusCode.Created, "{}");
        using var http = new HttpClient(handler);
        var sender = new TwilioSmsSender(http, Options(o => { o.AccountId = "AC1"; o.Secret = "s"; o.MessagingServiceSid = "MG9"; }), NullLogger<TwilioSmsSender>.Instance);

        await sender.SendAsync("+237650000001", "code", CancellationToken.None);

        Assert.Contains("MessagingServiceSid=MG9", handler.Content, StringComparison.Ordinal);
        Assert.DoesNotContain("From=", handler.Content, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Twilio_Refus_LeveUneErreur()
    {
        using var handler = new Recorder(HttpStatusCode.BadRequest, """{"code":21608,"message":"unverified"}""");
        using var http = new HttpClient(handler);
        var sender = new TwilioSmsSender(http, Options(o => { o.AccountId = "AC1"; o.Secret = "s"; o.Sender = "+1555"; }), NullLogger<TwilioSmsSender>.Instance);

        await Assert.ThrowsAsync<HttpRequestException>(() => sender.SendAsync("+237650000001", "code", CancellationToken.None));
    }

    [Fact]
    public async Task Vonage_NumeroSansPlus_EtStatutZero()
    {
        using var handler = new Recorder(HttpStatusCode.OK, """{"message-count":"1","messages":[{"status":"0","message-id":"x"}]}""");
        using var http = new HttpClient(handler);
        var sender = new VonageSmsSender(http, Options(o => { o.AccountId = "cle"; o.Secret = "secret"; o.Sender = "Joignable"; }), NullLogger<VonageSmsSender>.Instance);

        await sender.SendAsync("+237650000001", "Joignable : votre code est 123456.", CancellationToken.None);

        Assert.Equal("https://rest.nexmo.com/sms/json", handler.Request!.RequestUri!.ToString());
        Assert.Contains("to=237650000001", handler.Content, StringComparison.Ordinal);
        Assert.Contains("from=Joignable", handler.Content, StringComparison.Ordinal);
        Assert.Contains("api_key=cle", handler.Content, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Vonage_Erreur200_LeveUneErreur()
    {
        // Vonage répond 200 avec un statut non nul quand il refuse (ici : crédit épuisé).
        using var handler = new Recorder(HttpStatusCode.OK, """{"message-count":"1","messages":[{"status":"9","error-text":"Partner quota exceeded"}]}""");
        using var http = new HttpClient(handler);
        var sender = new VonageSmsSender(http, Options(o => { o.AccountId = "cle"; o.Secret = "secret"; o.Sender = "Joignable"; }), NullLogger<VonageSmsSender>.Instance);

        await Assert.ThrowsAsync<HttpRequestException>(() => sender.SendAsync("+237650000001", "code", CancellationToken.None));
    }

    [Fact]
    public async Task Infobip_JsonV3_EtCleApp()
    {
        using var handler = new Recorder(HttpStatusCode.OK, """{"bulkId":"b","messages":[{"messageId":"m","status":{"groupName":"PENDING"}}]}""");
        using var http = new HttpClient(handler);
        var sender = new InfobipSmsSender(http, Options(o => { o.BaseUrl = "https://abc.api.infobip.com/"; o.Secret = "cle-api"; }), NullLogger<InfobipSmsSender>.Instance);

        await sender.SendAsync("+237650000001", "Joignable : votre code est 123456.", CancellationToken.None);

        Assert.Equal("https://abc.api.infobip.com/sms/3/messages", handler.Request!.RequestUri!.ToString());
        Assert.Equal("App", handler.Request.Headers.Authorization!.Scheme);
        Assert.Equal("cle-api", handler.Request.Headers.Authorization.Parameter);
        Assert.Contains("\"to\":\"237650000001\"", handler.Content, StringComparison.Ordinal);
        Assert.Contains("\"sender\":\"InfoSMS\"", handler.Content, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Twilio", "Sms:AccountId")]
    [InlineData("Vonage", "Sms:Sender")]
    [InlineData("Infobip", "Sms:BaseUrl")]
    [InlineData("Brevo", "inconnu")]
    public void Validation_ReglagesManquants(string provider, string expected)
    {
        var result = new SmsProviderOptionsValidator().Validate(null, new SmsProviderOptions { Provider = provider, Secret = "s", AccountId = provider == "Vonage" ? "k" : "" });

        Assert.True(result.Failed);
        Assert.Contains(expected, result.FailureMessage, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("None")]
    [InlineData("Simulated")]
    public void Validation_SansFournisseurReel_Accepte(string provider) =>
        Assert.True(new SmsProviderOptionsValidator().Validate(null, new SmsProviderOptions { Provider = provider }).Succeeded);
}
