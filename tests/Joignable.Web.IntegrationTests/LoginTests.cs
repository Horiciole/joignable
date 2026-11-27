using System.Net;
using System.Text.RegularExpressions;
using Joignable.Application.Abstractions;
using Joignable.Application.Users;
using Joignable.Domain.Enums;
using Joignable.Infrastructure.WhatsApp;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Joignable.Web.IntegrationTests;

/// <summary>
/// Connexion par WhatsApp et sessions (JOI-016). Base propre à la classe : les tests avancent l’horloge.
/// </summary>
public sealed partial class LoginTests(JoignableFactory factory) : IClassFixture<JoignableFactory>
{
    private static readonly Uri Https = new("https://localhost");
    private static int _sequence = Random.Shared.Next(0, 4_000_000);

    private static string NewPhone() => $"+23769{Interlocked.Increment(ref _sequence):D7}";

    private sealed class Instance(WebApplicationFactory<Program> app, TestTimeProvider time) : IAsyncDisposable
    {
        public IServiceProvider Services => app.Services;

        public TestTimeProvider Time => time;

        public HttpClient NewBrowser() => app.CreateClient(new() { BaseAddress = Https, AllowAutoRedirect = false });

        public ValueTask DisposeAsync() => app.DisposeAsync();
    }

    /// <param name="superAdminPhone">Numéro désigné super administrateur par la configuration (JOI-040).</param>
    private Instance Start(string? superAdminPhone = null)
    {
        var time = new TestTimeProvider();
        _ = factory.Server;
        var adminHash = superAdminPhone is null
            ? null
            : Convert.ToBase64String(factory.Services.GetRequiredService<Joignable.Application.Abstractions.ILookupHasher>().Hash(superAdminPhone));
        var app = factory.WithWebHostBuilder(b =>
        {
            if (adminHash is not null)
            {
                b.UseSetting("Admin:SuperAdminPhoneHashes:0", adminHash);
            }

            b.ConfigureServices(s =>
            {
                s.RemoveAll<TimeProvider>();
                s.AddSingleton<TimeProvider>(time);
            });
        });
        _ = app.Server;
        return new Instance(app, time);
    }

    private static async Task<Guid> CreateUserAsync(Instance instance, string phone, params UserRole[] roles)
    {
        await using var scope = instance.Services.CreateAsyncScope();
        var user = scope.ServiceProvider.GetRequiredService<UserContacts>().NewUser(phone);
        foreach (var role in roles)
        {
            user.AddRole(role);
        }

        user.MarkPhoneVerified(DateTimeOffset.UtcNow);
        scope.ServiceProvider.GetRequiredService<IUserRepository>().Add(user);
        await AcceptLatestTextsAsync(scope.ServiceProvider, user.Id);
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
        return user.Id;
    }

    /// <summary>Le compte a accepté les CGU et la confidentialité en vigueur (sinon la connexion mène à JOI-011).</summary>
    internal static async Task AcceptLatestTextsAsync(IServiceProvider services, Guid userId)
    {
        var consents = services.GetRequiredService<Joignable.Application.Consents.ConsentService>();
        var repository = services.GetRequiredService<Joignable.Application.Consents.IConsentRepository>();
        foreach (var kind in Joignable.Application.Consents.ConsentService.AccountDocuments)
        {
            var latest = await repository.FindLatestAsync(kind);
            await consents.AcceptAsync(ConsentSubjectKind.Holder, userId, kind, latest!.Version, ConsentProof.Web);
        }
    }

    private static async Task<string> TokenAsync(HttpClient browser, string path)
    {
        var html = await browser.GetStringAsync(new Uri(path, UriKind.Relative));
        return AntiforgeryToken().Match(html).Groups[1].Value;
    }

    private static Task<HttpResponseMessage> PostFormAsync(HttpClient browser, string path, string token, params (string Key, string Value)[] fields) =>
        browser.PostAsync(new Uri(path, UriKind.Relative), new FormUrlEncodedContent(
            fields.Append((Key: "__RequestVerificationToken", Value: token)).Select(f => new KeyValuePair<string, string>(f.Key, f.Value))));

    /// <summary>Saisit le numéro et renvoie le code affiché sur la page d’attente.</summary>
    private static async Task<string> StartLoginAsync(HttpClient browser, string phone, string returnUrl = "/")
    {
        var token = await TokenAsync(browser, "/connexion");
        var response = await PostFormAsync(browser, "/connexion", token, ("Phone", phone), ("retour", returnUrl));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("/connexion/verifier", response.Headers.Location?.OriginalString, StringComparison.Ordinal);

        var html = await browser.GetStringAsync(response.Headers.Location);
        return DisplayedCode().Match(html).Groups[1].Value;
    }

    private static async Task SendWhatsAppAsync(HttpClient browser, string phone, string text)
    {
        var body = WhatsAppPayload.BuildTextMessage(phone, text, "wamid." + Guid.NewGuid().ToString("N"));
        using var content = new ByteArrayContent(body);
        content.Headers.ContentType = new("application/json");
        content.Headers.Add(WhatsAppSignature.HeaderName, WhatsAppSignature.Compute(body, JoignableFactory.WhatsAppAppSecret));
        var response = await browser.PostAsync(new Uri("/webhooks/whatsapp", UriKind.Relative), content);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static async Task<string> StatusAsync(HttpClient browser) =>
        await browser.GetStringAsync(new Uri("/connexion/verifier/statut", UriKind.Relative));

    private static async Task<HttpResponseMessage> CompleteAsync(HttpClient browser, string returnUrl = "/")
    {
        var token = await TokenAsync(browser, "/connexion/verifier");
        return await PostFormAsync(browser, "/connexion/verifier", token, ("retour", returnUrl));
    }

    /// <summary>Parcours complet ; renvoie le navigateur connecté.</summary>
    private static async Task<HttpClient> LogInAsync(Instance instance, string phone)
    {
        var browser = instance.NewBrowser();
        var code = await StartLoginAsync(browser, phone);
        await SendWhatsAppAsync(browser, phone, $"Joignable : mon code est {code}");
        var response = await CompleteAsync(browser);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/", response.Headers.Location?.OriginalString);
        return browser;
    }

    private static async Task<bool> IsSignedInAsync(HttpClient browser)
    {
        var response = await browser.GetAsync(new Uri("/deconnexion", UriKind.Relative));
        if (response.StatusCode == HttpStatusCode.OK)
        {
            return true;
        }

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("https://localhost/connexion", response.Headers.Location?.ToString(), StringComparison.Ordinal);
        return false;
    }

    [Fact]
    public async Task Connexion_ParWhatsApp_OuvreUneSession()
    {
        await using var instance = Start();
        var phone = NewPhone();
        var userId = await CreateUserAsync(instance, phone, UserRole.Holder);
        var browser = instance.NewBrowser();

        Assert.False(await IsSignedInAsync(browser));
        var code = await StartLoginAsync(browser, phone);
        Assert.Matches("^[2-9A-HJ-NP-Z]{4}-[2-9A-HJ-NP-Z]{4}$", code);
        Assert.Contains("\"pending\"", await StatusAsync(browser), StringComparison.Ordinal);

        // Sans message reçu, « J’ai envoyé le message » explique et ne connecte pas.
        var early = await CompleteAsync(browser);
        Assert.Equal(HttpStatusCode.OK, early.StatusCode);
        Assert.Contains("pas encore reçu", await early.Content.ReadAsStringAsync(), StringComparison.Ordinal);

        await SendWhatsAppAsync(browser, phone, $"Joignable : mon code est {code}");
        Assert.Contains("\"verified\"", await StatusAsync(browser), StringComparison.Ordinal);

        var response = await CompleteAsync(browser);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.True(await IsSignedInAsync(browser));

        await using var scope = instance.Services.CreateAsyncScope();
        var user = await scope.ServiceProvider.GetRequiredService<IUserRepository>().FindByIdAsync(userId);
        Assert.NotNull(user!.LastLoginAt);
    }

    [Fact]
    public async Task NumeroSansCompte_MemeParcoursPuisMessageNeutre()
    {
        await using var instance = Start();
        var phone = NewPhone();
        var browser = instance.NewBrowser();

        var code = await StartLoginAsync(browser, phone);
        await SendWhatsAppAsync(browser, phone, code);
        var response = await CompleteAsync(browser);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Aucun compte n’est associé à ce numéro", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.False(await IsSignedInAsync(browser));
    }

    [Fact]
    public async Task VerificationReussie_NeSertQuUneFois()
    {
        await using var instance = Start();
        var phone = NewPhone();
        await CreateUserAsync(instance, phone, UserRole.Holder);
        var browser = instance.NewBrowser();

        // Copie du cookie de vérification avant la connexion, rejouée ensuite dans un autre navigateur.
        var start = await PostFormAsync(browser, "/connexion", await TokenAsync(browser, "/connexion"), ("Phone", phone));
        var cookieHeader = start.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("__Host-joignable-verif=", StringComparison.Ordinal)).Split(';')[0];
        var code = DisplayedCode().Match(await browser.GetStringAsync(start.Headers.Location)).Groups[1].Value;
        await SendWhatsAppAsync(browser, phone, code);
        Assert.Equal(HttpStatusCode.Redirect, (await CompleteAsync(browser)).StatusCode);

        var other = instance.NewBrowser();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/connexion/verifier");
        request.Headers.Add("Cookie", cookieHeader);
        var page = await other.SendAsync(request);
        var token = AntiforgeryToken().Match(await page.Content.ReadAsStringAsync()).Groups[1].Value;
        var antiforgeryCookie = string.Join("; ", page.Headers.GetValues("Set-Cookie").Select(c => c.Split(';')[0]));
        using var replay = new HttpRequestMessage(HttpMethod.Post, "/connexion/verifier")
        {
            Content = new FormUrlEncodedContent([new("__RequestVerificationToken", token), new("retour", "/")]),
        };
        replay.Headers.Add("Cookie", cookieHeader + "; " + antiforgeryCookie);
        var response = await other.SendAsync(replay);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("n’est plus valable", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Titulaire_SessionGlissanteDeTrenteJours()
    {
        await using var instance = Start();
        var phone = NewPhone();
        await CreateUserAsync(instance, phone, UserRole.Holder);
        var browser = await LogInAsync(instance, phone);

        instance.Time.Advance(TimeSpan.FromDays(20));
        Assert.True(await IsSignedInAsync(browser)); // prolongée à cette visite
        instance.Time.Advance(TimeSpan.FromDays(25));
        Assert.True(await IsSignedInAsync(browser));
        instance.Time.Advance(TimeSpan.FromDays(31));
        Assert.False(await IsSignedInAsync(browser));
    }

    [Fact]
    public async Task Demandeur_DouzeHeuresSansProlongation()
    {
        await using var instance = Start();
        var phone = NewPhone();
        await CreateUserAsync(instance, phone, UserRole.Requester);
        var browser = await LogInAsync(instance, phone);

        instance.Time.Advance(TimeSpan.FromHours(7));
        Assert.True(await IsSignedInAsync(browser));
        instance.Time.Advance(TimeSpan.FromHours(4));
        Assert.True(await IsSignedInAsync(browser));
        instance.Time.Advance(TimeSpan.FromHours(2)); // 13 h après la connexion, malgré l’activité
        Assert.False(await IsSignedInAsync(browser));
    }

    [Fact]
    public async Task SuperAdministrateur_DeuxHeuresAbsolues()
    {
        var phone = NewPhone();
        await using var instance = Start(superAdminPhone: phone);
        await CreateUserAsync(instance, phone, UserRole.SuperAdmin, UserRole.Holder);
        var browser = await LogInAsync(instance, phone);

        instance.Time.Advance(TimeSpan.FromMinutes(90));
        Assert.True(await IsSignedInAsync(browser));
        instance.Time.Advance(TimeSpan.FromMinutes(31));
        Assert.False(await IsSignedInAsync(browser));
    }

    [Fact]
    public async Task Suspension_EffectiveALaRequeteSuivante()
    {
        await using var instance = Start();
        var phone = NewPhone();
        var userId = await CreateUserAsync(instance, phone, UserRole.Holder);
        var browser = await LogInAsync(instance, phone);
        Assert.True(await IsSignedInAsync(browser)); // état du compte mis en cache

        await using (var scope = instance.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<UserSessions>().ChangeStatusAsync(userId, UserStatus.Suspended);
        }

        Assert.False(await IsSignedInAsync(browser));

        // Et la reconnexion est refusée.
        var again = instance.NewBrowser();
        var code = await StartLoginAsync(again, phone);
        await SendWhatsAppAsync(again, phone, code);
        var response = await CompleteAsync(again);
        Assert.Contains("Ce compte est suspendu", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.False(await IsSignedInAsync(again));
    }

    [Fact]
    public async Task DeconnexionDeTousLesAppareils_CoupeLesAutresSessions()
    {
        await using var instance = Start();
        var phone = NewPhone();
        await CreateUserAsync(instance, phone, UserRole.Holder);
        var phoneBrowser = await LogInAsync(instance, phone);
        var laptop = await LogInAsync(instance, phone);
        Assert.True(await IsSignedInAsync(laptop));

        var token = await TokenAsync(phoneBrowser, "/deconnexion");
        var response = await PostFormAsync(phoneBrowser, "/deconnexion?handler=Partout", token);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

        Assert.False(await IsSignedInAsync(laptop));
        Assert.False(await IsSignedInAsync(phoneBrowser));
    }

    [Fact]
    public async Task Deconnexion_DeCetAppareilSeulement()
    {
        await using var instance = Start();
        var phone = NewPhone();
        await CreateUserAsync(instance, phone, UserRole.Holder);
        var first = await LogInAsync(instance, phone);
        var second = await LogInAsync(instance, phone);

        var token = await TokenAsync(first, "/deconnexion");
        await PostFormAsync(first, "/deconnexion", token);

        Assert.False(await IsSignedInAsync(first));
        Assert.True(await IsSignedInAsync(second));
    }

    [Theory]
    [InlineData("//exemple.org/piege", "/")]
    [InlineData("https://exemple.org/piege", "/")]
    [InlineData("/\\exemple.org", "/")]
    [InlineData("/deconnexion", "/deconnexion")]
    public async Task AdresseDeRetour_SeulementLocale(string returnUrl, string expected)
    {
        await using var instance = Start();
        var phone = NewPhone();
        await CreateUserAsync(instance, phone, UserRole.Holder);
        var browser = instance.NewBrowser();
        var code = await StartLoginAsync(browser, phone, returnUrl);
        await SendWhatsAppAsync(browser, phone, code);

        var response = await CompleteAsync(browser, returnUrl);

        Assert.Equal(expected, response.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task CreationDeVerifications_LimiteeParAdresse()
    {
        await using var instance = Start();
        var browser = instance.NewBrowser();
        var token = await TokenAsync(browser, "/connexion");

        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < 21; i++)
        {
            statuses.Add((await PostFormAsync(browser, "/connexion", token, ("Phone", NewPhone()))).StatusCode);
        }

        Assert.All(statuses.Take(20), s => Assert.Equal(HttpStatusCode.Redirect, s));
        Assert.Equal(HttpStatusCode.TooManyRequests, statuses[20]);
        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync(new Uri("/connexion", UriKind.Relative))).StatusCode);
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex AntiforgeryToken();

    [GeneratedRegex("<p class=\"code\"[^>]*>([^<]+)</p>")]
    private static partial Regex DisplayedCode();

    internal sealed class TestTimeProvider : TimeProvider
    {
        private DateTimeOffset _now = DateTimeOffset.UtcNow;

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan by) => _now += by;
    }
}
