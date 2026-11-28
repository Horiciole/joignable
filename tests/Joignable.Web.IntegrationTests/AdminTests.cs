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
using Microsoft.Extensions.Configuration;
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
    private Instance Start(string[] adminPhones, string? allowedNetwork = null, Action<IWebHostBuilderLike>? configure = null)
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
            configure?.Invoke(new IWebHostBuilderLike(b));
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

    /// <summary>Accès restreint au constructeur d’hôte pour les réglages propres à un test.</summary>
    public sealed class IWebHostBuilderLike(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder)
    {
        /// <summary>Ajouté après la configuration du factory : l’emporte sur elle.</summary>
        public void Setting(string key, string value) =>
            builder.ConfigureAppConfiguration((_, c) => c.AddInMemoryCollection([new KeyValuePair<string, string?>(key, value)]));

        public void Services(Action<IServiceCollection> configure) => builder.ConfigureServices(configure);

        public void Environment(string name) => Microsoft.AspNetCore.Hosting.HostingAbstractionsWebHostBuilderExtensions.UseEnvironment(builder, name);
    }

    /// <summary>Compte les déchiffrements de coordonnées (hors clés Data Protection).</summary>
    private sealed class SpyEncryptor(IFieldEncryptor inner) : IFieldEncryptor
    {
        private int _contactDecryptions;

        public int ContactDecryptions => Volatile.Read(ref _contactDecryptions);

        public byte[] Encrypt(string plaintext, Guid rowId, string column) => inner.Encrypt(plaintext, rowId, column);

        public string Decrypt(byte[] ciphertext, Guid rowId, string column)
        {
            if (column is "PhoneEnc" or "EmailEnc")
            {
                Interlocked.Increment(ref _contactDecryptions);
            }

            return inner.Decrypt(ciphertext, rowId, column);
        }

        public bool NeedsReencryption(byte[] ciphertext) => inner.NeedsReencryption(ciphertext);
    }

    private (Instance Instance, SpyEncryptor Spy) StartWithSpy(string adminPhone)
    {
        SpyEncryptor? spy = null;
        var instance = Start([adminPhone], configure: b => b.Services(s =>
        {
            s.RemoveAll<IFieldEncryptor>();
            s.AddSingleton<IFieldEncryptor>(sp => spy = new SpyEncryptor(new Joignable.Infrastructure.Security.AesGcmFieldEncryptor(
                sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<Joignable.Infrastructure.Security.CryptoOptions>>())));
        }));
        _ = instance.Services.GetRequiredService<IFieldEncryptor>();
        return (instance, spy!);
    }

    private static async Task<Guid> CreateHolderAsync(Instance instance, string phone)
    {
        await using var scope = instance.Services.CreateAsyncScope();
        var user = scope.ServiceProvider.GetRequiredService<UserContacts>().NewUser(phone);
        user.AddRole(UserRole.Holder);
        scope.ServiceProvider.GetRequiredService<IUserRepository>().Add(user);
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
        return user.Id;
    }

    [Fact]
    public async Task Coordonnees_SansMotif_RefuseesEtRienNEstDechiffre()
    {
        var adminPhone = NewPhone();
        var (instance, spy) = StartWithSpy(adminPhone);
        await using var _ = instance;
        var browser = await LogInAsync(instance, adminPhone);
        await EnrollAsync(instance, browser);
        var target = await CreateHolderAsync(instance, NewPhone());
        var before = spy.ContactDecryptions;

        var page = await PageAsync(browser, $"/admin/coordonnees/{target}");
        var empty = await PostAsync(browser, $"/admin/coordonnees/{target}", page);
        var withContact = await PostAsync(browser, $"/admin/coordonnees/{target}", page,
            ("Reason", "Requisition"), ("Detail", "Réquisition pour le +237 6 70 00 00 01"));

        Assert.Contains("Choisissez le motif", await empty.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.Contains("ni numéro ni adresse", await withContact.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.Equal(before, spy.ContactDecryptions);
        await using var scope = instance.Services.CreateAsyncScope();
        Assert.False(await scope.ServiceProvider.GetRequiredService<JoignableDbContext>().AdminAuditLog
            .AnyAsync(e => e.Action == "ContactViewed" && e.TargetId == target.ToString()));
    }

    [Fact]
    public async Task Coordonnees_SecondFacteurDePlusDeQuinzeMinutes_RedemandeLeCode()
    {
        var adminPhone = NewPhone();
        var (instance, spy) = StartWithSpy(adminPhone);
        await using var _ = instance;
        var browser = await LogInAsync(instance, adminPhone);
        var (secret, _) = await EnrollAsync(instance, browser);
        var target = await CreateHolderAsync(instance, NewPhone());
        var page = await PageAsync(browser, $"/admin/coordonnees/{target}");
        var before = spy.ContactDecryptions;

        instance.Time.Advance(TimeSpan.FromMinutes(16));
        var get = await browser.GetAsync(new Uri($"/admin/coordonnees/{target}", UriKind.Relative));
        var post = await PostAsync(browser, $"/admin/coordonnees/{target}", page, ("Reason", "TechnicalIncident"), ("Detail", "Incident numéro INC-2026-04"));

        Assert.StartsWith("/compte/second-facteur?retour=", get.Headers.Location?.OriginalString, StringComparison.Ordinal);
        Assert.Contains("recent=1", get.Headers.Location?.OriginalString, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Redirect, post.StatusCode);
        Assert.Equal(before, spy.ContactDecryptions);

        // Un code frais rouvre l’accès et ramène à la page demandée.
        var verified = await VerifyAsync(browser, CurrentCode(secret, instance.Time.GetUtcNow()), $"/admin/coordonnees/{target}");
        Assert.Equal($"/admin/coordonnees/{target}", verified.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task Coordonnees_AvecMotif_JournaliseesPuisAffichees()
    {
        var adminPhone = NewPhone();
        var (instance, spy) = StartWithSpy(adminPhone);
        await using var _ = instance;
        var browser = await LogInAsync(instance, adminPhone);
        await EnrollAsync(instance, browser);
        var targetPhone = NewPhone();
        var target = await CreateHolderAsync(instance, targetPhone);

        var page = await PageAsync(browser, $"/admin/coordonnees/{target}");
        Assert.DoesNotContain(targetPhone, WebUtility.HtmlDecode(page), StringComparison.Ordinal);
        var response = await PostAsync(browser, $"/admin/coordonnees/{target}", page, ("Reason", "UpheldReport"), ("Detail", "Signalement SIG-0042 instruit"));

        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        Assert.Contains(targetPhone, html, StringComparison.Ordinal);
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.Equal(1, spy.ContactDecryptions);

        await using var scope = instance.Services.CreateAsyncScope();
        var entry = await scope.ServiceProvider.GetRequiredService<JoignableDbContext>().AdminAuditLog
            .Where(e => e.Action == "ContactViewed" && e.TargetId == target.ToString()).SingleAsync();
        Assert.Equal("UpheldReport : Signalement SIG-0042 instruit", entry.Reason);
    }

    [Fact]
    public async Task ClesDeProtectionDesDonnees_ChiffreesEnBase()
    {
        await using var instance = Start([]);
        await PageAsync(instance.NewBrowser(), "/connexion"); // crée la clé si besoin

        await using var scope = instance.Services.CreateAsyncScope();
        var keys = await scope.ServiceProvider.GetRequiredService<JoignableDbContext>().DataProtectionKeys.Select(k => k.Xml).ToListAsync();
        Assert.NotEmpty(keys);
        Assert.All(keys, xml =>
        {
            Assert.Contains("joignableEncryptedKey", xml, StringComparison.Ordinal);
            Assert.DoesNotContain("<value>", xml, StringComparison.Ordinal);
        });
    }

    [Fact]
    public async Task Rotation_LaTacheRechiffreAvecLaNouvelleCle()
    {
        var phone = NewPhone();
        Guid id;
        await using (var before = Start([]))
        {
            id = await CreateHolderAsync(before, phone);
        }

        var newKey = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));
        await using var after = Start([], configure: b =>
        {
            b.Setting("Crypto:EncryptionKeys:k2", newKey);
            b.Setting("Crypto:CurrentKeyId", "k2");
        });
        var encryptor = after.Services.GetRequiredService<IFieldEncryptor>();
        await using (var scope = after.Services.CreateAsyncScope())
        {
            var user = await scope.ServiceProvider.GetRequiredService<IUserRepository>().FindByIdAsync(id);
            Assert.True(encryptor.NeedsReencryption(user!.PhoneEnc));
        }

        Assert.True(await after.Services.GetRequiredService<Joignable.Infrastructure.Jobs.ReencryptionJob>().RunOnceAsync());

        await using (var scope = after.Services.CreateAsyncScope())
        {
            var user = await scope.ServiceProvider.GetRequiredService<IUserRepository>().FindByIdAsync(id);
            Assert.False(encryptor.NeedsReencryption(user!.PhoneEnc));
            Assert.Equal(phone, scope.ServiceProvider.GetRequiredService<UserContacts>().ReadPhone(user));
        }
    }

    [Fact]
    public async Task SecondFacteurDesactiveEnDeveloppement_AdministrationSansCode()
    {
        var phone = NewPhone();
        await using var instance = Start([], configure: b =>
        {
            b.Environment("Development");
            b.Setting("Admin:SuperAdminPhoneHashes:0", HashOf(phone));
            b.Setting("Admin:RequireSecondFactor", "false");
        });
        var browser = await LogInAsync(instance, phone);

        Assert.Equal(HttpStatusCode.OK, (await AdminAsync(browser)).StatusCode);
        var target = await CreateHolderAsync(instance, NewPhone());
        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync(new Uri($"/admin/coordonnees/{target}", UriKind.Relative))).StatusCode);
        Assert.Equal("/admin", (await browser.GetAsync(new Uri("/compte/second-facteur", UriKind.Relative))).Headers.Location?.OriginalString);
    }

    [Fact]
    public void SecondFacteurDesactive_RefuseHorsDeveloppement()
    {
        using var app = factory.WithWebHostBuilder(b =>
            b.ConfigureAppConfiguration((_, c) => c.AddInMemoryCollection([new KeyValuePair<string, string?>("Admin:RequireSecondFactor", "false")])));

        var error = Assert.ThrowsAny<Exception>(() => app.Server);
        Assert.Contains("réservé au développement", error.ToString(), StringComparison.Ordinal);
    }
}

