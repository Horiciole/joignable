using System.Net;
using System.Text.RegularExpressions;
using Joignable.Application.Abstractions;
using Joignable.Domain.Enums;
using Joignable.Infrastructure.Messaging;
using Joignable.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Joignable.Web.IntegrationTests.TestFlows;

namespace Joignable.Web.IntegrationTests;

/// <summary>Repli SMS avec le fournisseur simulé (JOI-018). Base propre : les plafonds comptent les SMS de la base.</summary>
public sealed partial class SmsFallbackTests(JoignableFactory factory) : IClassFixture<JoignableFactory>
{
    private WebApplicationFactory<Program> App(int monthlyCap = 200) => factory.WithWebHostBuilder(b =>
    {
        b.UseSetting("Features:SmsFallbackEnabled", "true");
        b.UseSetting("Sms:Provider", "Simulated");
        b.UseSetting("Sms:MonthlyCap", monthlyCap.ToString(System.Globalization.CultureInfo.InvariantCulture));
    });

    private static string? LastSmsCode(WebApplicationFactory<Program> app, string phone) =>
        app.Services.GetRequiredService<SimulatedSmsSender>().Messages
            .Where(m => m.To == phone).Select(m => SmsCode().Match(m.Text).Groups[1].Value).FirstOrDefault();

    /// <summary>Démarre une connexion et demande le SMS ; renvoie le navigateur et la page obtenue.</summary>
    private static async Task<(HttpClient Browser, string Html)> StartLoginWithSmsAsync(WebApplicationFactory<Program> app, string phone)
    {
        var browser = Browser(app);
        var start = await PostAsync(browser, "/connexion", await GetAsync(browser, "/connexion"), ("Phone", phone));
        var waiting = await browser.GetStringAsync(start.Headers.Location);
        Assert.Contains("Recevoir un code par SMS", WebUtility.HtmlDecode(waiting), StringComparison.Ordinal);
        var sms = await PostAsync(browser, "/connexion/verifier?handler=Sms", waiting, ("retour", "/"));
        return (browser, await TextAsync(sms));
    }

    [Fact]
    public async Task ConnexionParSms_CodeRecuPuisSaisi()
    {
        await using var app = App();
        var phone = NewPhone();
        await CreateHolderAsync(app.Services, phone);

        var (browser, html) = await StartLoginWithSmsAsync(app, phone);
        Assert.Contains("Un code à 6 chiffres vient de partir par SMS", html, StringComparison.Ordinal);
        var code = LastSmsCode(app, phone);
        Assert.Matches("^[0-9]{6}$", code);

        var wrong = await PostAsync(browser, "/connexion/verifier?handler=SmsCode", html, ("SmsCode", code == "000000" ? "111111" : "000000"), ("retour", "/"));
        Assert.Contains("Code incorrect", await TextAsync(wrong), StringComparison.Ordinal);

        var ok = await PostAsync(browser, "/connexion/verifier?handler=SmsCode", html, ("SmsCode", code!), ("retour", "/"));
        Assert.Equal(HttpStatusCode.Redirect, ok.StatusCode);
        Assert.Equal("/", ok.Headers.Location?.OriginalString);
        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync(new Uri("/deconnexion", UriKind.Relative))).StatusCode);
    }

    [Fact]
    public async Task UnSmsParNumeroEtParJour()
    {
        await using var app = App();
        var phone = NewPhone();
        await CreateHolderAsync(app.Services, phone);
        await StartLoginWithSmsAsync(app, phone);

        var (_, html) = await StartLoginWithSmsAsync(app, phone);

        Assert.Contains("déjà été envoyé à ce numéro aujourd’hui", html, StringComparison.Ordinal);
        Assert.Single(app.Services.GetRequiredService<SimulatedSmsSender>().Messages, m => m.To == phone);
    }

    [Fact]
    public async Task PlafondMensuel_BloqueSansCasserLaPage_EtPrevientLeSuperAdministrateur()
    {
        await using var probe = App();
        int sent;
        Guid adminId;
        await using (var scope = probe.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<JoignableDbContext>();
            var monthStart = new DateTimeOffset(DateTimeOffset.UtcNow.Year, DateTimeOffset.UtcNow.Month, 1, 0, 0, 0, TimeSpan.Zero);
            sent = await db.Verifications.CountAsync(v => v.Channel == VerificationChannel.Sms && v.CreatedAt >= monthStart);
            var admin = scope.ServiceProvider.GetRequiredService<Application.Users.UserContacts>().NewUser(NewPhone());
            admin.AddRole(UserRole.SuperAdmin);
            db.Users.Add(admin);
            await db.SaveChangesAsync();
            adminId = admin.Id;
        }

        await using var app = App(monthlyCap: sent + 1);
        var first = NewPhone();
        await CreateHolderAsync(app.Services, first);
        Assert.Contains("vient de partir", (await StartLoginWithSmsAsync(app, first)).Html, StringComparison.Ordinal);

        var second = NewPhone();
        await CreateHolderAsync(app.Services, second);
        var (browser, html) = await StartLoginWithSmsAsync(app, second);

        Assert.Contains("momentanément indisponible", html, StringComparison.Ordinal);
        Assert.Contains("Envoyez ce message depuis le téléphone", html, StringComparison.Ordinal); // la page WhatsApp reste utilisable
        Assert.Null(LastSmsCode(app, second));
        await using var check = app.Services.CreateAsyncScope();
        var alerts = await check.ServiceProvider.GetRequiredService<JoignableDbContext>().Notifications.Where(n => n.UserId == adminId).ToListAsync();
        Assert.Contains(alerts, n => n.Message.Contains("Plafond mensuel de SMS atteint", StringComparison.Ordinal));
        _ = browser;
    }

    [Fact]
    public async Task ProcheSansWhatsApp_ValideParSms()
    {
        await using var app = App();
        var holderPhone = NewPhone();
        await CreateHolderAsync(app.Services, holderPhone);
        var holder = Browser(app);
        await LogInAsync(holder, holderPhone);
        var relationPhone = NewPhone();
        var form = await GetAsync(holder, "/proches/ajouter");
        var added = await PostAsync(holder, "/proches/ajouter", form, ("FirstName", "Paul"), ("LastName", "Essomba"), ("Phone", relationPhone), ("Kind", "Friend"), ("Priority", "Last"));
        var invitation = WebUtility.HtmlDecode(await GetAsync(holder, added.Headers.Location!.OriginalString));
        var path = new Uri(InviteUrl().Match(invitation).Groups[1].Value).AbsolutePath;

        var proche = Browser(app);
        var page = await GetAsync(proche, path);
        await PostAsync(proche, $"{path}?handler=Accept", page, ("Mode", "Direct"), ("Consent", "true"));
        var waiting = await GetAsync(proche, "/invitation/verifier");
        var smsPage = await TextAsync(await PostAsync(proche, "/invitation/verifier?handler=Sms", waiting));
        var done = await PostAsync(proche, "/invitation/verifier?handler=SmsCode", smsPage, ("SmsCode", LastSmsCode(app, relationPhone)!));

        Assert.Contains("Merci, c’est confirmé", await TextAsync(done), StringComparison.Ordinal);
        await using var scope = app.Services.CreateAsyncScope();
        var relation = await scope.ServiceProvider.GetRequiredService<JoignableDbContext>().Relations.SingleAsync(r => r.FirstName == "Paul" && r.LastName == "Essomba");
        Assert.Equal(RelationStatus.Validated, relation.Status);
        Assert.Equal(VerificationChannel.Sms, relation.ValidatedVia);
    }

    [Fact]
    public async Task RepliDesactive_PasDeBoutonSms()
    {
        await using var app = factory.WithWebHostBuilder(b => b.UseSetting("Features:SmsFallbackEnabled", "false"));
        var browser = Browser(app);
        var start = await PostAsync(browser, "/connexion", await GetAsync(browser, "/connexion"), ("Phone", NewPhone()));

        Assert.DoesNotContain("Recevoir un code par SMS", WebUtility.HtmlDecode(await browser.GetStringAsync(start.Headers.Location)), StringComparison.Ordinal);
        _ = app.Services.GetRequiredService<IClock>();
    }

    [GeneratedRegex("votre code est ([0-9]{6})")]
    private static partial Regex SmsCode();

    [GeneratedRegex("data-testid=\"invite-url\">([^<]+)<")]
    private static partial Regex InviteUrl();
}
