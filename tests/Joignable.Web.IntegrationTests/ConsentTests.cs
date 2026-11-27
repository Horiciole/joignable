using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Joignable.Application.Abstractions;
using Joignable.Application.Consents;
using Joignable.Application.Users;
using Joignable.Domain.Consents;
using Joignable.Domain.Enums;
using Joignable.Infrastructure.Persistence;
using Joignable.Infrastructure.WhatsApp;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Joignable.Web.IntegrationTests;

/// <summary>CGU, confidentialité et consentements versionnés (JOI-011). Base propre : un test publie une version 2.</summary>
public sealed partial class ConsentTests(JoignableFactory factory) : IClassFixture<JoignableFactory>
{
    private static readonly Uri Https = new("https://localhost");
    private static int _sequence = Random.Shared.Next(0, 4_000_000);

    private static string NewPhone() => $"+23767{Interlocked.Increment(ref _sequence):D7}";

    private IServiceProvider Services
    {
        get
        {
            _ = factory.Server;
            return factory.Services;
        }
    }

    private HttpClient NewBrowser() => factory.CreateClient(new() { BaseAddress = Https, AllowAutoRedirect = false });

    private static string LegalFile(string slug)
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var path = Path.Combine(dir.FullName, "src", "Joignable.Web", "Legal", slug + ".md");
            if (File.Exists(path))
            {
                return path;
            }
        }

        throw new FileNotFoundException(slug);
    }

    [Theory]
    [InlineData("cgu", "Conditions générales d’utilisation")]
    [InlineData("confidentialite", "Politique de confidentialité")]
    [InlineData("consentement-proche", "Consentement du proche")]
    public async Task Textes_AffichesAvecVersionEtMentionDeBrouillon(string slug, string title)
    {
        var html = WebUtility.HtmlDecode(await NewBrowser().GetStringAsync(new Uri("/" + slug, UriKind.Relative)));

        Assert.Contains("<h1>", html, StringComparison.Ordinal);
        Assert.Contains(title, html, StringComparison.Ordinal);
        Assert.Contains("Version 1, publiée le", html, StringComparison.Ordinal);
        Assert.Contains("Brouillon", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Cgu_MentionnentLAccesDuSuperAdministrateur()
    {
        var html = WebUtility.HtmlDecode(await NewBrowser().GetStringAsync(new Uri("/cgu", UriKind.Relative)));
        Assert.Contains("Accès du super administrateur pendant le lancement", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(ConsentDocumentKind.Terms, "cgu")]
    [InlineData(ConsentDocumentKind.Privacy, "confidentialite")]
    [InlineData(ConsentDocumentKind.RelationConsent, "consentement-proche")]
    public async Task EmpreinteEnregistree_CorrespondAuTexteAffiche(ConsentDocumentKind kind, string slug)
    {
        var expected = SHA256.HashData(Encoding.UTF8.GetBytes(File.ReadAllText(LegalFile(slug)).ReplaceLineEndings("\n")));

        await using var scope = Services.CreateAsyncScope();
        var document = await scope.ServiceProvider.GetRequiredService<IConsentRepository>().FindAsync(kind, 1);

        Assert.NotNull(document);
        Assert.Equal(expected, document.ContentHash);
    }

    [Fact]
    public async Task TexteModifieSansNouvelleVersion_DemarrageRefuse()
    {
        await using var scope = Services.CreateAsyncScope();
        var consents = scope.ServiceProvider.GetRequiredService<ConsentService>();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            consents.EnsurePublishedAsync(ConsentDocumentKind.Terms, 1, new byte[32], DateTimeOffset.UtcNow));
        Assert.Contains("Augmentez sa version", ex.Message, StringComparison.Ordinal);
    }

    private async Task<Guid> CreateHolderAsync(string phone)
    {
        await using var scope = Services.CreateAsyncScope();
        var user = scope.ServiceProvider.GetRequiredService<UserContacts>().NewUser(phone);
        user.AddRole(UserRole.Holder);
        scope.ServiceProvider.GetRequiredService<IUserRepository>().Add(user);
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
        return user.Id;
    }

    private static string Token(string html) => AntiforgeryToken().Match(html).Groups[1].Value;

    private static Task<HttpResponseMessage> PostAsync(HttpClient browser, string path, string html, params (string Key, string Value)[] fields) =>
        browser.PostAsync(new Uri(path, UriKind.Relative), new FormUrlEncodedContent(
            fields.Append((Key: "__RequestVerificationToken", Value: Token(html)))
                .Select(f => new KeyValuePair<string, string>(f.Key, f.Value))));

    /// <summary>Connexion complète ; renvoie le navigateur et la redirection finale.</summary>
    private static async Task<(HttpClient Browser, string? Location)> LogInAsync(HttpClient browser, string phone)
    {
        var loginPage = await browser.GetStringAsync(new Uri("/connexion", UriKind.Relative));
        var start = await PostAsync(browser, "/connexion", loginPage, ("Phone", phone));
        var waiting = await browser.GetStringAsync(start.Headers.Location);
        var code = DisplayedCode().Match(waiting).Groups[1].Value;

        var body = WhatsAppPayload.BuildTextMessage(phone, code, "wamid." + Guid.NewGuid().ToString("N"));
        using var content = new ByteArrayContent(body);
        content.Headers.ContentType = new("application/json");
        content.Headers.Add(WhatsAppSignature.HeaderName, WhatsAppSignature.Compute(body, JoignableFactory.WhatsAppAppSecret));
        await browser.PostAsync(new Uri("/webhooks/whatsapp", UriKind.Relative), content);

        var done = await PostAsync(browser, "/connexion/verifier", waiting, ("retour", "/"));
        return (browser, done.Headers.Location?.OriginalString);
    }

    private async Task<IReadOnlyList<ConsentRecord>> RecordsAsync(Guid userId)
    {
        await using var scope = Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IConsentRepository>().ListRecordsAsync(ConsentSubjectKind.Holder, userId);
    }

    [Fact]
    public async Task Connexion_SansAcceptation_DemandeLesTextesPuisNeLesRedemandePlus()
    {
        var phone = NewPhone();
        var userId = await CreateHolderAsync(phone);

        var (browser, location) = await LogInAsync(NewBrowser(), phone);
        Assert.Equal("/cgu/accepter?retour=%2F", location);

        var page = await browser.GetStringAsync(new Uri("/cgu/accepter?retour=%2F", UriKind.Relative));
        var refused = await PostAsync(browser, "/cgu/accepter", page, ("TermsVersion", "1"), ("PrivacyVersion", "1"), ("retour", "/"));
        Assert.Contains("Cochez la case", WebUtility.HtmlDecode(await refused.Content.ReadAsStringAsync()), StringComparison.Ordinal);
        Assert.Empty(await RecordsAsync(userId));

        var accepted = await PostAsync(browser, "/cgu/accepter", page, ("TermsVersion", "1"), ("PrivacyVersion", "1"), ("Accepted", "true"), ("retour", "/"));
        Assert.Equal("/", accepted.Headers.Location?.OriginalString);
        var records = await RecordsAsync(userId);
        Assert.Equal(2, records.Count);
        Assert.All(records, r => Assert.Equal(ConsentProof.Web, r.Proof));

        var (_, again) = await LogInAsync(NewBrowser(), phone);
        Assert.Equal("/", again);
    }

    [Fact]
    public async Task NouvelleVersion_AcceptationDeLAncienneAfficheeRefusee_EtRedemandeeALaConnexion()
    {
        var phone = NewPhone();
        var userId = await CreateHolderAsync(phone);
        await using (var scope = Services.CreateAsyncScope())
        {
            await LoginTests.AcceptLatestTextsAsync(scope.ServiceProvider, userId);
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
        }

        try
        {
            await NewVersionScenarioAsync(phone, userId);
        }
        finally
        {
            // Les autres tests de la classe attendent la version 1 comme dernière version.
            await using var connection = new Npgsql.NpgsqlConnection(factory.AdminConnectionString);
            await connection.OpenAsync();
            await using var command = new Npgsql.NpgsqlCommand(
                """
                DELETE FROM "ConsentRecords" WHERE "DocumentId" IN (SELECT "Id" FROM "ConsentDocuments" WHERE "Version" = 2);
                DELETE FROM "ConsentDocuments" WHERE "Version" = 2;
                """, connection);
            await command.ExecuteNonQueryAsync();
        }
    }

    private async Task NewVersionScenarioAsync(string phone, Guid userId)
    {
        var (browser, first) = await LogInAsync(NewBrowser(), phone);
        Assert.Equal("/", first);
        var page = await browser.GetStringAsync(new Uri("/cgu/accepter", UriKind.Relative)); // affiche la version 1

        // Version 2 des CGU publiée pendant la lecture.
        await using (var scope = Services.CreateAsyncScope())
        {
            scope.ServiceProvider.GetRequiredService<IConsentRepository>()
                .Add(ConsentDocument.Publish(ConsentDocumentKind.Terms, 2, SHA256.HashData("v2"u8), DateTimeOffset.UtcNow));
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
        }

        var stale = await PostAsync(browser, "/cgu/accepter", page, ("TermsVersion", "1"), ("PrivacyVersion", "1"), ("Accepted", "true"));
        Assert.Contains("Les textes ont changé", WebUtility.HtmlDecode(await stale.Content.ReadAsStringAsync()), StringComparison.Ordinal);
        Assert.Equal(2, (await RecordsAsync(userId)).Count); // rien de plus

        var (_, next) = await LogInAsync(NewBrowser(), phone);
        Assert.Equal("/cgu/accepter?retour=%2F", next);

        await using (var scope = Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<JoignableDbContext>();
            var v2 = await db.ConsentDocuments.SingleAsync(d => d.Kind == ConsentDocumentKind.Terms && d.Version == 2);
            var outcome = await scope.ServiceProvider.GetRequiredService<ConsentService>()
                .AcceptAsync(ConsentSubjectKind.Holder, userId, ConsentDocumentKind.Terms, 2, ConsentProof.Web);
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
            Assert.Equal(ConsentOutcome.Recorded, outcome);
            Assert.Contains(await RecordsAsync(userId), r => r.DocumentId == v2.Id);
        }
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex AntiforgeryToken();

    [GeneratedRegex("<p class=\"code\"[^>]*>([^<]+)</p>")]
    private static partial Regex DisplayedCode();
}
