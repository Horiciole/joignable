using System.Net;
using System.Text.RegularExpressions;
using Joignable.Application.Consents;
using Joignable.Domain.Enums;
using Joignable.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using static Joignable.Web.IntegrationTests.TestFlows;

namespace Joignable.Web.IntegrationTests;

/// <summary>Jalon M3 : profil, QR, pages publiques, proches, consentement, réglages (JOI-015, JOI-020 à JOI-026).</summary>
public sealed partial class RelationsTests(JoignableFactory factory) : IClassFixture<JoignableFactory>
{
    private IServiceProvider Services
    {
        get
        {
            _ = factory.Server;
            return factory.Services;
        }
    }

    private async Task<(HttpClient Browser, Guid UserId, Domain.Profiles.Profile Profile, string Phone)> HolderAsync(
        string firstName = "Marie", bool showFirstName = true, string? email = null)
    {
        var phone = NewPhone();
        var (userId, profile) = await CreateHolderAsync(Services, phone, firstName, verifiedEmail: email, showFirstName: showFirstName);
        var browser = Browser(factory);
        Assert.Equal("/", await LogInAsync(browser, phone));
        return (browser, userId, profile, phone);
    }

    /// <summary>Ajoute un proche par le formulaire ; renvoie son identifiant et le lien d’invitation affiché.</summary>
    private static async Task<(Guid Id, string InviteUrl, string WhatsAppHref)> AddRelationAsync(
        HttpClient browser, string phone, string firstName = "Joseph", string priority = "Last")
    {
        var form = await GetAsync(browser, "/proches/ajouter");
        var response = await PostAsync(browser, "/proches/ajouter", form,
            ("FirstName", firstName), ("LastName", "Ngo"), ("Phone", phone), ("Kind", "Sibling"), ("Priority", priority));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var location = response.Headers.Location!.OriginalString;
        var id = Guid.Parse(location.Split('/')[2]);
        var page = WebUtility.HtmlDecode(await GetAsync(browser, location));
        return (id, InviteUrl().Match(page).Groups[1].Value, WhatsAppLink().Match(page).Groups[1].Value);
    }

    private static string TokenOf(string inviteUrl) => inviteUrl[(inviteUrl.LastIndexOf('/') + 1)..];

    private async Task<Domain.Relations.Relation> RelationAsync(Guid id)
    {
        await using var scope = Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<JoignableDbContext>().Relations.AsNoTracking().SingleAsync(r => r.Id == id);
    }

    /// <summary>Le proche ouvre son lien, accepte, et envoie le code depuis <paramref name="fromPhone"/>.</summary>
    private async Task AcceptAsync(string token, string fromPhone, string mode = "Direct")
    {
        var proche = Browser(factory);
        var page = await GetAsync(proche, $"/i/{token}");
        var accept = await PostAsync(proche, $"/i/{token}?handler=Accept", page, ("Mode", mode), ("Consent", "true"));
        Assert.Equal(HttpStatusCode.Redirect, accept.StatusCode);
        var waiting = await GetAsync(proche, "/invitation/verifier");
        await SendWhatsAppAsync(proche, fromPhone, $"Joignable : mon code est {DisplayedCode(waiting)}");
    }

    [Fact]
    public async Task Profil_AfficheCodeQrEtProchesParPriorite()
    {
        var (browser, _, profile, _) = await HolderAsync("Awa");
        await AddRelationAsync(browser, NewPhone(), "Joseph");

        var html = WebUtility.HtmlDecode(await GetAsync(browser, "/profil"));

        Assert.Contains("Bonjour Awa", html, StringComparison.Ordinal);
        Assert.Contains(profile.DisplayCode, html, StringComparison.Ordinal);
        Assert.Contains("data:image/svg+xml;base64,", html, StringComparison.Ordinal);
        Assert.Contains("Joseph Ngo", html, StringComparison.Ordinal);
        Assert.Contains("En attente", html, StringComparison.Ordinal);
        Assert.Contains("class=\"tabbar\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Invitation_MessageAvecSeulementPrenomDuTitulaireEtLien()
    {
        var (browser, _, _, _) = await HolderAsync("Awa");
        var relationPhone = NewPhone();

        var (_, inviteUrl, whatsApp) = await AddRelationAsync(browser, relationPhone, "Joseph");

        Assert.StartsWith($"https://wa.me/{relationPhone.TrimStart('+')}?text=", whatsApp, StringComparison.Ordinal);
        var message = Uri.UnescapeDataString(whatsApp[(whatsApp.IndexOf("text=", StringComparison.Ordinal) + 5)..]);
        Assert.Equal(Pages.Relations.InvitationModel.Message("Awa", inviteUrl), message);
        Assert.DoesNotContain("Joseph", message, StringComparison.Ordinal);
        Assert.DoesNotContain("Ngo", message, StringComparison.Ordinal);
        Assert.DoesNotContain(relationPhone.TrimStart('+'), message, StringComparison.Ordinal);
        Assert.Matches("/i/[A-Za-z0-9_-]{43}$", inviteUrl);
    }

    [Fact]
    public async Task Ajout_RefuseSonPropreNumeroEtLesDoublons()
    {
        var (browser, _, _, holderPhone) = await HolderAsync();
        var relationPhone = NewPhone();
        await AddRelationAsync(browser, relationPhone);

        var form = await GetAsync(browser, "/proches/ajouter");
        var own = await PostAsync(browser, "/proches/ajouter", form, ("FirstName", "Moi"), ("LastName", "Même"), ("Phone", holderPhone), ("Kind", "Other"), ("Priority", "Last"));
        var dup = await PostAsync(browser, "/proches/ajouter", form, ("FirstName", "Joseph"), ("LastName", "Bis"), ("Phone", relationPhone), ("Kind", "Other"), ("Priority", "Last"));

        Assert.Contains("votre propre numéro", await TextAsync(own), StringComparison.Ordinal);
        Assert.Contains("déjà dans votre liste", await TextAsync(dup), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Proche_ValideDepuisSonNumero_PasDepuisCeluiDuTitulaire()
    {
        var (browser, holderId, _, holderPhone) = await HolderAsync(email: $"titulaire-{Guid.NewGuid():N}@exemple.test");
        var relationPhone = NewPhone();
        var (id, inviteUrl, _) = await AddRelationAsync(browser, relationPhone);
        var token = TokenOf(inviteUrl);

        // Le titulaire envoie lui-même le bon code depuis son numéro : ignoré.
        var proche = Browser(factory);
        var page = await GetAsync(proche, $"/i/{token}");
        Assert.Contains("Marie Ngo vous demande", await TextAsync(await proche.GetAsync(new Uri($"/i/{token}", UriKind.Relative))), StringComparison.Ordinal);
        await PostAsync(proche, $"/i/{token}?handler=Accept", page, ("Mode", "Direct"), ("Consent", "true"));
        var waiting = await GetAsync(proche, "/invitation/verifier");
        var code = DisplayedCode(waiting);
        await SendWhatsAppAsync(proche, holderPhone, $"Joignable : mon code est {code}");
        Assert.Equal(RelationStatus.Pending, (await RelationAsync(id)).Status);

        // Depuis le numéro du proche : validé.
        await SendWhatsAppAsync(proche, relationPhone, $"Joignable : mon code est {code}");
        var relation = await RelationAsync(id);
        Assert.Equal(RelationStatus.Validated, relation.Status);
        Assert.Equal(VerificationChannel.WhatsApp, relation.ValidatedVia);
        Assert.Contains("Merci, c’est confirmé", await TextAsync(await PostAsync(proche, "/invitation/verifier", waiting)), StringComparison.Ordinal);

        await using var scope = Services.CreateAsyncScope();
        var sp = scope.ServiceProvider;
        var records = await sp.GetRequiredService<IConsentRepository>().ListRecordsAsync(ConsentSubjectKind.Relation, id);
        Assert.Equal(ConsentProof.WhatsApp, Assert.Single(records).Proof);
        var db = sp.GetRequiredService<JoignableDbContext>();
        Assert.Contains(await db.Notifications.Where(n => n.UserId == holderId).ToListAsync(), n => n.Kind == NotificationKind.RelationValidated);
        Assert.True(await db.Outbox.AnyAsync(m => m.Template == "Notification" && m.Status == OutboxStatus.Pending));
        Assert.Contains("Validée", WebUtility.HtmlDecode(await GetAsync(browser, "/profil")), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Refus_EffaceLesCoordonnees()
    {
        var (browser, _, _, _) = await HolderAsync();
        var (id, inviteUrl, _) = await AddRelationAsync(browser, NewPhone());
        var proche = Browser(factory);
        var page = await GetAsync(proche, new Uri(inviteUrl).AbsolutePath);

        var response = await PostAsync(proche, $"{new Uri(inviteUrl).AbsolutePath}?handler=Refuse", page);

        Assert.Contains("Vous avez refusé", await TextAsync(response), StringComparison.Ordinal);
        var relation = await RelationAsync(id);
        Assert.Equal(RelationStatus.Refused, relation.Status);
        Assert.Null(relation.PhoneEnc);
        Assert.Null(relation.PhoneHash);
        Assert.Equal(HttpStatusCode.NotFound, (await proche.GetAsync(new Uri(inviteUrl))).StatusCode);
    }

    [Fact]
    public async Task ModeRelais_ExigeUnCompteAuNumeroDuProche()
    {
        var (browser, _, _, _) = await HolderAsync();
        var relationPhone = NewPhone();
        var (id, inviteUrl, _) = await AddRelationAsync(browser, relationPhone);
        var path = new Uri(inviteUrl).AbsolutePath;
        var proche = Browser(factory);
        var page = await GetAsync(proche, path);

        var refused = await PostAsync(proche, $"{path}?handler=Accept", page, ("Mode", "Relay"), ("Consent", "true"));
        Assert.Contains("demande un compte Joignable", await TextAsync(refused), StringComparison.Ordinal);

        await CreateHolderAsync(Services, relationPhone, "Joseph");
        await AcceptAsync(TokenOf(inviteUrl), relationPhone, "Relay");
        var relation = await RelationAsync(id);
        Assert.Equal(RelationMode.Relay, relation.Mode);
        Assert.NotNull(relation.UserId);
    }

    [Fact]
    public async Task Priorites_SansTrouNiDoublon()
    {
        var (browser, _, _, _) = await HolderAsync();
        var a = (await AddRelationAsync(browser, NewPhone(), "Aline")).Id;
        var b = (await AddRelationAsync(browser, NewPhone(), "Bruno")).Id;
        var c = (await AddRelationAsync(browser, NewPhone(), "Carine", "First")).Id;
        async Task<int[]> Order(params Guid[] ids) => [.. await Task.WhenAll(ids.Select(async i => (await RelationAsync(i)).Priority))];
        Assert.Equal("2,3,1", string.Join(',', await Order(a, b, c)));

        var edit = await GetAsync(browser, $"/proches/{b}");
        await PostAsync(browser, $"/proches/{b}", edit, ("Kind", "Friend"), ("Priority", "1"));
        Assert.Equal("3,1,2", string.Join(',', await Order(a, b, c)));

        var withdraw = await PostAsync(browser, $"/proches/{c}?handler=Withdraw", edit);
        Assert.Equal(HttpStatusCode.Redirect, withdraw.StatusCode);
        Assert.Equal("2,1", string.Join(',', await Order(a, b)));
        var removed = await RelationAsync(c);
        Assert.Equal(RelationStatus.Withdrawn, removed.Status);
        Assert.Null(removed.PhoneEnc);
    }

    [Fact]
    public async Task ProcheDUnAutreTitulaire_Introuvable()
    {
        var (first, _, _, _) = await HolderAsync();
        var (id, _, _) = await AddRelationAsync(first, NewPhone());
        var (second, _, _, _) = await HolderAsync();

        Assert.Equal(HttpStatusCode.NotFound, (await second.GetAsync(new Uri($"/proches/{id}", UriKind.Relative))).StatusCode);
        var page = await GetAsync(second, "/proches/ajouter");
        Assert.Equal(HttpStatusCode.NotFound, (await PostAsync(second, $"/proches/{id}?handler=Withdraw", page)).StatusCode);
        Assert.Equal(RelationStatus.Pending, (await RelationAsync(id)).Status);
    }

    [Fact]
    public async Task ProcheValide_PeutSeRetirerAvecSonLien()
    {
        var (browser, _, _, _) = await HolderAsync();
        var relationPhone = NewPhone();
        var (id, inviteUrl, _) = await AddRelationAsync(browser, relationPhone);
        await AcceptAsync(TokenOf(inviteUrl), relationPhone);
        var proche = Browser(factory);
        var path = new Uri(inviteUrl).AbsolutePath;
        var page = await GetAsync(proche, path);
        Assert.Contains("Vous êtes un contact de", WebUtility.HtmlDecode(page), StringComparison.Ordinal);

        var response = await PostAsync(proche, $"{path}?handler=Withdraw", page);

        Assert.Contains("ne faites plus partie", await TextAsync(response), StringComparison.Ordinal);
        var relation = await RelationAsync(id);
        Assert.Equal(RelationStatus.Withdrawn, relation.Status);
        Assert.Null(relation.PhoneEnc);
    }

    [Fact]
    public async Task Invitation_ExpireApresSeptJours()
    {
        var (browser, _, _, _) = await HolderAsync();
        var (_, inviteUrl, _) = await AddRelationAsync(browser, NewPhone());
        var time = new LoginTests.TestTimeProvider();
        time.Advance(TimeSpan.FromDays(8));
        await using var later = factory.WithWebHostBuilder(b => b.ConfigureServices(s =>
        {
            s.RemoveAll<TimeProvider>();
            s.AddSingleton<TimeProvider>(time);
        }));

        Assert.True(await later.Services.GetRequiredService<Joignable.Infrastructure.Jobs.ExpirationJob>().RunOnceAsync());

        Assert.Equal(HttpStatusCode.NotFound, (await Browser(factory).GetAsync(new Uri(inviteUrl))).StatusCode);
    }

    [Fact]
    public async Task PagesPubliques_JetonRevoqueOuSupprimeCommeInconnu()
    {
        var (browser, _, profile, _) = await HolderAsync("Awa");
        var visitor = Browser(factory);

        var page = await visitor.GetAsync(new Uri($"/p/{profile.PublicToken}", UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        Assert.Contains("Vous avez scanné le code de Awa", await TextAsync(page), StringComparison.Ordinal);
        Assert.Contains("noindex", page.Headers.GetValues("X-Robots-Tag").Single(), StringComparison.Ordinal);

        var byCode = await visitor.GetAsync(new Uri($"/c/{profile.DisplayCode.ToLowerInvariant()}", UriKind.Relative));
        Assert.Equal($"/p/{profile.PublicToken}", byCode.Headers.Location?.OriginalString);

        var unknown = await visitor.GetAsync(new Uri("/p/jeton-inconnu-0000000000", UriKind.Relative));
        var unknownBody = await unknown.Content.ReadAsStringAsync();

        await PostAsync(browser, "/profil?handler=Regenerate", await GetAsync(browser, "/profil"));
        var revoked = await visitor.GetAsync(new Uri($"/p/{profile.PublicToken}", UriKind.Relative));
        Assert.Equal(unknown.StatusCode, revoked.StatusCode);
        Assert.Equal(unknownBody, await revoked.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.NotFound, (await visitor.GetAsync(new Uri($"/c/{profile.ShortCode}", UriKind.Relative))).StatusCode);
    }

    [Fact]
    public async Task Suppression_PagePubliqueCommeInconnue_ProchesEffaces_SessionCoupee()
    {
        var (browser, _, _, _) = await HolderAsync();
        var (id, _, _) = await AddRelationAsync(browser, NewPhone());
        var profileHtml = await GetAsync(browser, "/profil");
        var token = Regex.Match(WebUtility.HtmlDecode(profileHtml), "data-testid=\"short-code\">JN-([A-Z0-9]{4})-([A-Z0-9]{4})<").Groups;
        var code = token[1].Value + token[2].Value;
        string publicToken;
        await using (var scope = Services.CreateAsyncScope())
        {
            publicToken = (await scope.ServiceProvider.GetRequiredService<Application.Users.IProfileRepository>().FindByShortCodeAsync(code))!.PublicToken;
        }

        var settings = await GetAsync(browser, "/reglages");
        var wrong = await PostAsync(browser, "/reglages?handler=Delete", settings, ("Confirmation", "non"));
        Assert.Contains("Tapez SUPPRIMER", await TextAsync(wrong), StringComparison.Ordinal);
        var done = await PostAsync(browser, "/reglages?handler=Delete", settings, ("Confirmation", "SUPPRIMER"));
        Assert.Equal(HttpStatusCode.Redirect, done.StatusCode);

        var visitor = Browser(factory);
        var gone = await visitor.GetAsync(new Uri($"/p/{publicToken}", UriKind.Relative));
        var unknown = await visitor.GetAsync(new Uri("/p/jeton-inconnu-0000000000", UriKind.Relative));
        Assert.Equal(unknown.StatusCode, gone.StatusCode);
        Assert.Equal(await unknown.Content.ReadAsStringAsync(), await gone.Content.ReadAsStringAsync());
        Assert.Null((await RelationAsync(id)).PhoneEnc);
        Assert.NotEqual(HttpStatusCode.OK, (await browser.GetAsync(new Uri("/profil", UriKind.Relative))).StatusCode);
    }

    [Fact]
    public async Task Export_SansLesNumerosDesProches()
    {
        var (browser, _, _, holderPhone) = await HolderAsync();
        var relationPhone = NewPhone();
        await AddRelationAsync(browser, relationPhone, "Joseph");

        var response = await browser.GetAsync(new Uri("/reglages/export", UriKind.Relative));
        var json = await response.Content.ReadAsStringAsync();

        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        Assert.Contains("Joseph", json, StringComparison.Ordinal);
        Assert.Contains(holderPhone, json, StringComparison.Ordinal);
        Assert.DoesNotContain(relationPhone.TrimStart('+')[3..], json, StringComparison.Ordinal);
    }

    [Fact]
    public async Task VerificationEmail_LienUniqueEtAncienneAdresseGardeeJusquAuClic()
    {
        var (browser, userId, _, _) = await HolderAsync(email: $"ancienne-{Guid.NewGuid():N}@exemple.test");
        var settings = await GetAsync(browser, "/reglages");
        var newEmail = $"nouvelle-{Guid.NewGuid():N}@exemple.test";

        await PostAsync(browser, "/reglages?handler=Email", settings, ("Email", newEmail));

        string link;
        await using (var scope = Services.CreateAsyncScope())
        {
            var sp = scope.ServiceProvider;
            var user = await sp.GetRequiredService<Application.Users.IUserRepository>().FindByIdAsync(userId);
            Assert.StartsWith("ancienne-", sp.GetRequiredService<Application.Users.UserContacts>().ReadEmail(user!), StringComparison.Ordinal);
            var message = await sp.GetRequiredService<JoignableDbContext>().Outbox
                .Where(m => m.Template == "EmailVerification").OrderByDescending(m => m.CreatedAt).FirstAsync();
            link = Regex.Match(message.Payload, "\"link\":\\s*\"([^\"]+)\"").Groups[1].Value;
        }

        var visitor = Browser(factory);
        Assert.Contains("Adresse vérifiée", await TextAsync(await visitor.GetAsync(new Uri(link, UriKind.Relative))), StringComparison.Ordinal);
        Assert.Contains("Lien plus valable", await TextAsync(await visitor.GetAsync(new Uri(link, UriKind.Relative))), StringComparison.Ordinal);

        await using (var scope = Services.CreateAsyncScope())
        {
            var sp = scope.ServiceProvider;
            var user = await sp.GetRequiredService<Application.Users.IUserRepository>().FindByIdAsync(userId);
            Assert.Equal(newEmail, sp.GetRequiredService<Application.Users.UserContacts>().ReadEmail(user!));
            Assert.NotNull(user!.EmailVerifiedAt);
        }
    }

    [GeneratedRegex("data-testid=\"invite-url\">([^<]+)<")]
    private static partial Regex InviteUrl();

    [GeneratedRegex("href=\"(https://wa\\.me/[^\"]+)\"")]
    private static partial Regex WhatsAppLink();
}
