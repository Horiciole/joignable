using System.Net;
using System.Text.RegularExpressions;
using Joignable.Application.Abstractions;
using Joignable.Application.Users;
using Joignable.Domain.Enums;
using Joignable.Infrastructure.Persistence;
using Joignable.Infrastructure.WhatsApp;
using Joignable.Web.Account;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OtpNet;

namespace Joignable.Web.IntegrationTests;

/// <summary>Espace super administrateur et second facteur (JOI-040). Base propre à la classe.</summary>
public sealed partial class AdminTests(JoignableFactory factory) : IClassFixture<JoignableFactory>
{
    private static readonly Uri Https = new("https://localhost");
    private static int _sequence = Random.Shared.Next(0, 4_000_000);

    private static string NewPhone() => $"+23765{Interlocked.Increment(ref _sequence):D7}";

    private sealed class Instance(WebApplicationFactory<Program> app, LoginTests.TestTimeProvider time) : IAsyncDisposable
    {
        public IServiceProvider Services => app.Services;

        public LoginTests.TestTimeProvider Time => time;

        public HttpClient NewBrowser() => app.CreateClient(new() { BaseAddress = Https, AllowAutoRedirect = false });

        public ValueTask DisposeAsync() => app.DisposeAsync();
    }

    private string HashOf(string phone)
    {
        _ = factory.Server;
        return Convert.ToBase64String(factory.Services.GetRequiredService<ILookupHasher>().Hash(phone));
    }

    /// <summary>Instance dont <paramref name="adminPhones"/> sont les super administrateurs désignés.</summary>
    private Instance Start(string[] adminPhones, string? allowedNetwork = null)
    {
        var hashes = adminPhones.Select(HashOf).ToArray();
        var time = new LoginTests.TestTimeProvider();
        var app = factory.WithWebHostBuilder(b =>
        {
            for (var i = 0; i < hashes.Length; i++)
            {
                b.UseSetting($"Admin:SuperAdminPhoneHashes:{i}", hashes[i]);
            }

            if (allowedNetwork is not null)
            {
                b.UseSetting("Admin:AllowedNetworks:0", allowedNetwork);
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

    private static async Task<string> PageAsync(HttpClient browser, string path) =>
        await browser.GetStringAsync(new Uri(path, UriKind.Relative));

    private static string Token(string html) => AntiforgeryToken().Match(html).Groups[1].Value;

    private static Task<HttpResponseMessage> PostAsync(HttpClient browser, string path, string html, params (string Key, string Value)[] fields) =>
        browser.PostAsync(new Uri(path, UriKind.Relative), new FormUrlEncodedContent(
            fields.Append((Key: "__RequestVerificationToken", Value: Token(html)))
                .Select(f => new KeyValuePair<string, string>(f.Key, f.Value))));

    private static async Task<HttpClient> LogInAsync(Instance instance, string phone)
    {
        var browser = instance.NewBrowser();
        var start = await PostAsync(browser, "/connexion", await PageAsync(browser, "/connexion"), ("Phone", phone));
        var waiting = await browser.GetStringAsync(start.Headers.Location);
        var code = DisplayedCode().Match(waiting).Groups[1].Value;

        var body = WhatsAppPayload.BuildTextMessage(phone, code, "wamid." + Guid.NewGuid().ToString("N"));
        using var content = new ByteArrayContent(body);
        content.Headers.ContentType = new("application/json");
        content.Headers.Add(WhatsAppSignature.HeaderName, WhatsAppSignature.Compute(body, JoignableFactory.WhatsAppAppSecret));
        Assert.Equal(HttpStatusCode.OK, (await browser.PostAsync(new Uri("/webhooks/whatsapp", UriKind.Relative), content)).StatusCode);

        var done = await PostAsync(browser, "/connexion/verifier", waiting, ("retour", "/"));
        Assert.Equal(HttpStatusCode.Redirect, done.StatusCode);
        return browser;
    }

    private static string CurrentCode(string secret, DateTimeOffset at) =>
        new Totp(Base32Encoding.ToBytes(secret)).ComputeTotp(at.UtcDateTime);

    /// <summary>Enrôle le second facteur ; renvoie le secret et les codes de secours.</summary>
    private static async Task<(string Secret, string[] RecoveryCodes)> EnrollAsync(Instance instance, HttpClient browser)
    {
        var page = await PageAsync(browser, "/compte/second-facteur?retour=%2Fadmin");
        var secret = Secret().Match(page).Groups[1].Value.Replace(" ", string.Empty, StringComparison.Ordinal);
        var pending = PendingSecret().Match(page).Groups[1].Value;
        var response = await PostAsync(browser, "/compte/second-facteur?handler=Enroll", page,
            ("PendingSecret", WebUtility.HtmlDecode(pending)), ("Code", CurrentCode(secret, instance.Time.GetUtcNow())), ("retour", "/admin"));
        var html = await response.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var codes = RecoveryCodePattern().Matches(html).Select(m => m.Groups[1].Value).ToArray();
        return (secret, codes);
    }

    private static async Task<HttpResponseMessage> VerifyAsync(HttpClient browser, string code, string returnUrl = "/admin")
    {
        var page = await PageAsync(browser, $"/compte/second-facteur?retour={Uri.EscapeDataString(returnUrl)}");
        return await PostAsync(browser, "/compte/second-facteur?handler=Verify", page, ("Code", code), ("retour", returnUrl));
    }

    private static Task<HttpResponseMessage> AdminAsync(HttpClient browser) =>
        browser.GetAsync(new Uri("/admin", UriKind.Relative));

    private static async Task<IReadOnlyList<string>> AuditActionsAsync(Instance instance)
    {
        await using var scope = instance.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<JoignableDbContext>().AdminAuditLog
            .OrderBy(e => e.Id).Select(e => e.Action).ToListAsync();
    }

    [Fact]
    public async Task NumeroDesigne_SansCompte_SeConnecteEtDoitActiverLeSecondFacteur()
    {
        var phone = NewPhone();
        await using var instance = Start([phone]);
        var browser = await LogInAsync(instance, phone);

        var response = await AdminAsync(browser);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/compte/second-facteur?retour=%2Fadmin", response.Headers.Location?.OriginalString);

        var page = await PageAsync(browser, "/compte/second-facteur?retour=%2Fadmin");
        Assert.Contains("Activer le second facteur", page, StringComparison.Ordinal);
        Assert.Contains("src=\"data:image/svg+xml;base64,", WebUtility.HtmlDecode(page), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Enrolement_CodeFauxRefuse_PuisCodesDeSecoursEtAccesAdmin()
    {
        var phone = NewPhone();
        await using var instance = Start([phone]);
        var browser = await LogInAsync(instance, phone);

        var page = await PageAsync(browser, "/compte/second-facteur");
        var wrong = await PostAsync(browser, "/compte/second-facteur?handler=Enroll", page,
            ("PendingSecret", WebUtility.HtmlDecode(PendingSecret().Match(page).Groups[1].Value)), ("Code", "000000"));
        Assert.Contains("Ce code ne correspond pas", await wrong.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Redirect, (await AdminAsync(browser)).StatusCode);

        var (_, codes) = await EnrollAsync(instance, browser);
        Assert.Equal(SecondFactorService.RecoveryCodeCount, codes.Length);
        Assert.Equal(HttpStatusCode.OK, (await AdminAsync(browser)).StatusCode);
        Assert.Contains("SecondFactorEnrolled", await AuditActionsAsync(instance));
    }

    [Fact]
    public async Task ConnexionSuivante_CodeTotpExigeEtNonRejouable()
    {
        var phone = NewPhone();
        await using var instance = Start([phone]);
        var first = await LogInAsync(instance, phone);
        var (secret, _) = await EnrollAsync(instance, first);

        instance.Time.Advance(TimeSpan.FromMinutes(1));
        var second = await LogInAsync(instance, phone);
        Assert.Equal(HttpStatusCode.Redirect, (await AdminAsync(second)).StatusCode);

        var code = CurrentCode(secret, instance.Time.GetUtcNow());
        var ok = await VerifyAsync(second, code);
        Assert.Equal(HttpStatusCode.Redirect, ok.StatusCode);
        Assert.Equal("/admin", ok.Headers.Location?.OriginalString);
        Assert.Equal(HttpStatusCode.OK, (await AdminAsync(second)).StatusCode);

        // Le même code, intercepté, ne sert pas dans une autre session.
        var third = await LogInAsync(instance, phone);
        var replay = await VerifyAsync(third, code);
        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        Assert.Contains("Code refusé", await replay.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Redirect, (await AdminAsync(third)).StatusCode);
    }

    [Fact]
    public async Task CodeDeSecours_ServeUneSeuleFois()
    {
        var phone = NewPhone();
        await using var instance = Start([phone]);
        var (_, codes) = await EnrollAsync(instance, await LogInAsync(instance, phone));

        var second = await LogInAsync(instance, phone);
        Assert.Equal(HttpStatusCode.Redirect, (await VerifyAsync(second, codes[0].ToLowerInvariant())).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await AdminAsync(second)).StatusCode);

        var third = await LogInAsync(instance, phone);
        Assert.Equal(HttpStatusCode.OK, (await VerifyAsync(third, codes[0])).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await AdminAsync(third)).StatusCode);
        Assert.Contains("RecoveryCodeUsed", await AuditActionsAsync(instance));
    }

    [Fact]
    public async Task CinqCodesFaux_CoupentLaSession()
    {
        var phone = NewPhone();
        await using var instance = Start([phone]);
        await EnrollAsync(instance, await LogInAsync(instance, phone));
        var browser = await LogInAsync(instance, phone);

        HttpResponseMessage last = null!;
        for (var i = 0; i < SecondFactorModelMaxFailures; i++)
        {
            last = await VerifyAsync(browser, "111111");
        }

        Assert.Equal(HttpStatusCode.Redirect, last.StatusCode);
        Assert.Equal("/connexion", last.Headers.Location?.OriginalString);
        var after = await AdminAsync(browser);
        Assert.StartsWith("https://localhost/connexion", after.Headers.Location?.ToString(), StringComparison.Ordinal);
        Assert.Contains("SecondFactorLocked", await AuditActionsAsync(instance));
    }

    private const int SecondFactorModelMaxFailures = 5;

    [Fact]
    public async Task TitulaireOrdinaire_AccesRefuseSansPassageParLeSecondFacteur()
    {
        var phone = NewPhone();
        await using var instance = Start([NewPhone()]);
        await using (var scope = instance.Services.CreateAsyncScope())
        {
            var user = scope.ServiceProvider.GetRequiredService<UserContacts>().NewUser(phone);
            user.AddRole(UserRole.Holder);
            scope.ServiceProvider.GetRequiredService<IUserRepository>().Add(user);
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
        }

        var browser = await LogInAsync(instance, phone);

        Assert.Equal("/erreur/403", (await AdminAsync(browser)).Headers.Location?.OriginalString);
        Assert.Equal(HttpStatusCode.Redirect, (await browser.GetAsync(new Uri("/compte/second-facteur", UriKind.Relative))).StatusCode);
    }

    [Fact]
    public async Task NumeroRetireDeLaConfiguration_PerdLeRoleALaConnexionSuivante()
    {
        var phone = NewPhone();
        await using (var designated = Start([phone]))
        {
            await EnrollAsync(designated, await LogInAsync(designated, phone));
        }

        await using var withdrawn = Start([NewPhone()]);
        var browser = await LogInAsync(withdrawn, phone);

        Assert.Equal("/erreur/403", (await AdminAsync(browser)).Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task SessionDeDeuxHeures_NonProlongeeParLeSecondFacteur()
    {
        var phone = NewPhone();
        await using var instance = Start([phone]);
        var browser = await LogInAsync(instance, phone);

        instance.Time.Advance(TimeSpan.FromMinutes(90));
        await EnrollAsync(instance, browser);
        Assert.Equal(HttpStatusCode.OK, (await AdminAsync(browser)).StatusCode);

        instance.Time.Advance(TimeSpan.FromMinutes(31)); // 2 h 01 après la connexion
        Assert.Equal(HttpStatusCode.Redirect, (await AdminAsync(browser)).StatusCode);
    }

    [Fact]
    public async Task ListeBlancheDAdresses_AilleursLAdministrationNExistePas()
    {
        var phone = NewPhone();
        await using var instance = Start([phone], allowedNetwork: "203.0.113.0/24");
        var browser = await LogInAsync(instance, phone);

        Assert.Equal(HttpStatusCode.NotFound, (await AdminAsync(browser)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync(new Uri("/compte/second-facteur", UriKind.Relative))).StatusCode);
    }

    [Fact]
    public async Task PagesDAdministration_TrenteRequetesParMinute()
    {
        var phone = NewPhone();
        await using var instance = Start([phone]);
        var browser = await LogInAsync(instance, phone);
        await EnrollAsync(instance, browser);

        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < 31; i++)
        {
            statuses.Add((await AdminAsync(browser)).StatusCode);
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, statuses[^1]);
    }

    [Fact]
    public void SecondFacteurRecent_QuinzeMinutes()
    {
        var now = DateTimeOffset.UtcNow;
        static System.Security.Claims.ClaimsPrincipal With(DateTimeOffset at) => new(new System.Security.Claims.ClaimsIdentity(
            [new System.Security.Claims.Claim(Joignable.Web.Infrastructure.JoignableClaims.SecondFactor, at.ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture))], "test"));

        Assert.True(SecondFactorRedirect.IsRecent(With(now.AddMinutes(-14)), now, RequireRecentSecondFactorAttribute.MaxAge));
        Assert.False(SecondFactorRedirect.IsRecent(With(now.AddMinutes(-16)), now, RequireRecentSecondFactorAttribute.MaxAge));
        Assert.False(SecondFactorRedirect.IsRecent(new(new System.Security.Claims.ClaimsIdentity()), now, RequireRecentSecondFactorAttribute.MaxAge));
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex AntiforgeryToken();

    [GeneratedRegex("<p class=\"code\"[^>]*>([^<]+)</p>")]
    private static partial Regex DisplayedCode();

    [GeneratedRegex("data-testid=\"totp-secret\">([^<]+)<")]
    private static partial Regex Secret();

    [GeneratedRegex("name=\"PendingSecret\" value=\"([^\"]+)\"")]
    private static partial Regex PendingSecret();

    [GeneratedRegex("<li class=\"code\">([^<]+)</li>")]
    private static partial Regex RecoveryCodePattern();
}
