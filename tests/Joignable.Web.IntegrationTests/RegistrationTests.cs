using System.Net;
using System.Text.RegularExpressions;
using Joignable.Application.Abstractions;
using Joignable.Application.Consents;
using Joignable.Application.Invites;
using Joignable.Application.Users;
using Joignable.Domain.Enums;
using Joignable.Infrastructure.Persistence;
using Joignable.Infrastructure.WhatsApp;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Joignable.Web.IntegrationTests;

/// <summary>Inscription du titulaire (JOI-014). Base propre à la classe.</summary>
public sealed partial class RegistrationTests(JoignableFactory factory) : IClassFixture<JoignableFactory>
{
    private static readonly Uri Https = new("https://localhost");
    private static int _sequence = Random.Shared.Next(0, 4_000_000);

    private static string NewPhone() => $"+23768{Interlocked.Increment(ref _sequence):D7}";

    private WebApplicationFactory<Program> App(bool registrationOpen = false) =>
        registrationOpen ? factory.WithWebHostBuilder(b => b.UseSetting("Features:RegistrationOpen", "true")) : factory;

    private static HttpClient NewBrowser(WebApplicationFactory<Program> app) =>
        app.CreateClient(new() { BaseAddress = Https, AllowAutoRedirect = false });

    private async Task<string> NewInviteAsync()
    {
        _ = factory.Server;
        await using var scope = factory.Services.CreateAsyncScope();
        return (await scope.ServiceProvider.GetRequiredService<PilotInviteService>().CreateBatchAsync(1, TimeSpan.FromDays(1), null))[0];
    }

    private static string Token(string html) => AntiforgeryToken().Match(html).Groups[1].Value;

    private static Task<HttpResponseMessage> PostAsync(HttpClient browser, string path, string html, IEnumerable<(string Key, string Value)> fields) =>
        browser.PostAsync(new Uri(path, UriKind.Relative), new FormUrlEncodedContent(
            fields.Append((Key: "__RequestVerificationToken", Value: Token(html)))
                .Select(f => new KeyValuePair<string, string>(f.Key, f.Value))));

    private static List<(string, string)> Form(string phone, string? invite, string? email = null, bool accept = true)
    {
        var fields = new List<(string, string)>
        {
            ("Phone", phone), ("FirstName", "Évélyne"), ("LastName", "Ngo  Mbarga"), ("City", "Yaoundé"),
            ("ShowFirstName", "true"), ("TermsVersion", "1"), ("PrivacyVersion", "1"),
        };
        if (invite is not null)
        {
            fields.Add(("InviteCode", invite.ToLowerInvariant()));
        }

        if (email is not null)
        {
            fields.Add(("Email", email));
        }

        if (accept)
        {
            fields.Add(("AcceptTerms", "true"));
        }

        return fields;
    }

    /// <summary>Envoie le formulaire ; renvoie la page d’attente (ou le formulaire en erreur) et le code affiché.</summary>
    private static async Task<(HttpResponseMessage Response, string? Code, string Html)> SubmitAsync(HttpClient browser, List<(string, string)> fields)
    {
        var form = await browser.GetStringAsync(new Uri("/inscription", UriKind.Relative));
        var response = await PostAsync(browser, "/inscription", form, fields);
        if (response.StatusCode != HttpStatusCode.Redirect)
        {
            return (response, null, WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync()));
        }

        Assert.Equal("/inscription/verifier", response.Headers.Location?.OriginalString);
        var waiting = await browser.GetStringAsync(response.Headers.Location);
        return (response, DisplayedCode().Match(waiting).Groups[1].Value, waiting);
    }

    private static async Task SendWhatsAppAsync(HttpClient browser, string phone, string code)
    {
        var body = WhatsAppPayload.BuildTextMessage(phone, $"Joignable : mon code est {code}", "wamid." + Guid.NewGuid().ToString("N"));
        using var content = new ByteArrayContent(body);
        content.Headers.ContentType = new("application/json");
        content.Headers.Add(WhatsAppSignature.HeaderName, WhatsAppSignature.Compute(body, JoignableFactory.WhatsAppAppSecret));
        Assert.Equal(HttpStatusCode.OK, (await browser.PostAsync(new Uri("/webhooks/whatsapp", UriKind.Relative), content)).StatusCode);
    }

    private static async Task<HttpResponseMessage> CompleteAsync(HttpClient browser, string waitingHtml) =>
        await PostAsync(browser, "/inscription/verifier", waitingHtml, []);

    private static async Task<HttpResponseMessage> RegisterAsync(HttpClient browser, string phone, string? invite, string? email = null)
    {
        var (_, code, waiting) = await SubmitAsync(browser, Form(phone, invite, email));
        Assert.NotNull(code);
        await SendWhatsAppAsync(browser, phone, code);
        return await CompleteAsync(browser, waiting);
    }

    private async Task<int> CountUsersAsync(string phone)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var hash = scope.ServiceProvider.GetRequiredService<ILookupHasher>().Hash(phone);
        return await scope.ServiceProvider.GetRequiredService<JoignableDbContext>().Users.CountAsync(u => u.PhoneHash == hash);
    }

    [Fact]
    public async Task ParcoursComplet_CreeCompteProfilConsentementsEtSession()
    {
        var phone = NewPhone();
        var invite = await NewInviteAsync();
        var browser = NewBrowser(factory);

        var response = await RegisterAsync(browser, phone, invite, "Evelyne.Ngo@Exemple.test");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/", response.Headers.Location?.OriginalString);
        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync(new Uri("/deconnexion", UriKind.Relative))).StatusCode);

        await using var scope = factory.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var user = await services.GetRequiredService<IUserRepository>().FindByPhoneAsync(phone);
        Assert.NotNull(user);
        Assert.True(user.HasRole(UserRole.Holder));
        Assert.NotNull(user.PhoneVerifiedAt);
        Assert.Equal("evelyne.ngo@exemple.test", services.GetRequiredService<UserContacts>().ReadEmail(user));

        var profile = await services.GetRequiredService<IProfileRepository>().FindByUserAsync(user.Id);
        Assert.NotNull(profile);
        Assert.Equal("Ngo Mbarga", profile.LastName);
        Assert.Equal("ngo mbarga", profile.LastNameNormalized);
        Assert.Equal("evelyne", profile.FirstNameNormalized);
        Assert.Equal("yaounde", profile.CityNormalized);
        Assert.True(profile.ShowFirstName);
        Assert.Equal(22, profile.PublicToken.Length);
        Assert.Matches("^[2-9A-HJ-NP-Z]{8}$", profile.ShortCode);

        var records = await services.GetRequiredService<IConsentRepository>().ListRecordsAsync(ConsentSubjectKind.Holder, user.Id);
        Assert.Equal(2, records.Count);
        Assert.False(await services.GetRequiredService<PilotInviteService>().IsValidAsync(invite));
    }

    [Fact]
    public async Task NumeroDejaInscrit_MemeParcoursPuisMessageNeutre_SansSecondCompte()
    {
        var phone = NewPhone();
        Assert.Equal(HttpStatusCode.Redirect, (await RegisterAsync(NewBrowser(factory), phone, await NewInviteAsync())).StatusCode);

        var secondInvite = await NewInviteAsync();
        var browser = NewBrowser(factory);
        var (submit, code, waiting) = await SubmitAsync(browser, Form(phone, secondInvite));
        Assert.Equal(HttpStatusCode.Redirect, submit.StatusCode); // rien ne trahit le compte existant avant la preuve
        await SendWhatsAppAsync(browser, phone, code!);
        var response = await CompleteAsync(browser, waiting);

        Assert.Contains("Ce numéro a déjà un compte", WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync()), StringComparison.Ordinal);
        Assert.Equal(1, await CountUsersAsync(phone));
        await using var scope = factory.Services.CreateAsyncScope();
        Assert.True(await scope.ServiceProvider.GetRequiredService<PilotInviteService>().IsValidAsync(secondInvite));
    }

    [Fact]
    public async Task CodeDInvitation_ObligatoireEtValide()
    {
        var browser = NewBrowser(factory);

        var (missing, _, missingHtml) = await SubmitAsync(browser, Form(NewPhone(), invite: null));
        var (unknown, _, unknownHtml) = await SubmitAsync(browser, Form(NewPhone(), "ABCD-EFGH-JKMN"));

        Assert.Equal(HttpStatusCode.OK, missing.StatusCode);
        Assert.Contains("Ce code d’invitation n’est pas valable", missingHtml, StringComparison.Ordinal);
        Assert.Contains("Ce code d’invitation n’est pas valable", unknownHtml, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.OK, unknown.StatusCode);
    }

    [Fact]
    public async Task ConditionsNonAcceptees_Refuse()
    {
        var (response, _, html) = await SubmitAsync(NewBrowser(factory), Form(NewPhone(), await NewInviteAsync(), accept: false));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Acceptez les conditions", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task MemeCodeDInvitation_DeuxInscriptionsSimultanees_UneSeuleReussit()
    {
        var invite = await NewInviteAsync();
        var phones = new[] { NewPhone(), NewPhone() };
        var browsers = phones.Select(_ => NewBrowser(factory)).ToArray();
        var waits = new List<string>();
        for (var i = 0; i < 2; i++)
        {
            var (_, code, waiting) = await SubmitAsync(browsers[i], Form(phones[i], invite));
            await SendWhatsAppAsync(browsers[i], phones[i], code!);
            waits.Add(waiting);
        }

        var responses = await Task.WhenAll(Enumerable.Range(0, 2).Select(i => CompleteAsync(browsers[i], waits[i])));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Redirect);
        var loser = Array.FindIndex(responses, r => r.StatusCode != HttpStatusCode.Redirect);
        Assert.Contains("code d’invitation n’est plus valable", WebUtility.HtmlDecode(await responses[loser].Content.ReadAsStringAsync()), StringComparison.Ordinal);
        Assert.Equal(0, await CountUsersAsync(phones[loser])); // rien de créé pour le perdant
    }

    [Fact]
    public async Task InscriptionOuverte_SansCodeDInvitation()
    {
        await using var app = App(registrationOpen: true);
        var browser = NewBrowser(app);
        Assert.DoesNotContain("InviteCode", await browser.GetStringAsync(new Uri("/inscription", UriKind.Relative)), StringComparison.Ordinal);

        var phone = NewPhone();
        var response = await RegisterAsync(browser, phone, invite: null);

        Assert.Equal("/", response.Headers.Location?.OriginalString);
        Assert.Equal(1, await CountUsersAsync(phone));
    }

    [Fact]
    public async Task EmailDejaUtilise_RienNEstCree()
    {
        var email = $"pris-{Guid.NewGuid():N}@exemple.test";
        await RegisterAsync(NewBrowser(factory), NewPhone(), await NewInviteAsync(), email);
        var phone = NewPhone();
        var invite = await NewInviteAsync();

        var response = await RegisterAsync(NewBrowser(factory), phone, invite, email);

        Assert.Contains("déjà utilisée par un autre compte", WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync()), StringComparison.Ordinal);
        Assert.Equal(0, await CountUsersAsync(phone));
        await using var scope = factory.Services.CreateAsyncScope();
        Assert.True(await scope.ServiceProvider.GetRequiredService<PilotInviteService>().IsValidAsync(invite));
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex AntiforgeryToken();

    [GeneratedRegex("<p class=\"code\"[^>]*>([^<]+)</p>")]
    private static partial Regex DisplayedCode();
}
