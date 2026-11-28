using System.Net;
using System.Text.RegularExpressions;
using Joignable.Application.Abstractions;
using Joignable.Application.Identity;
using Joignable.Application.Users;
using Joignable.Domain.Enums;
using Joignable.Domain.Identity;
using Joignable.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Serilog.Core;
using Serilog.Events;
using static Joignable.Web.IntegrationTests.TestFlows;

namespace Joignable.Web.IntegrationTests;

/// <summary>Revue de sécurité (JOI-048) : contrôles automatiques sur un parcours complet.</summary>
public sealed partial class SecurityReviewTests(JoignableFactory factory) : IClassFixture<JoignableFactory>
{
    private sealed class CapturingSink : ILogEventSink
    {
        private readonly List<string> _lines = [];

        public void Emit(LogEvent logEvent)
        {
            ArgumentNullException.ThrowIfNull(logEvent);
            var writer = new StringWriter();
            logEvent.RenderMessage(writer, System.Globalization.CultureInfo.InvariantCulture);
            foreach (var property in logEvent.Properties)
            {
                writer.Write($" {property.Key}={property.Value}");
            }

            writer.Write(logEvent.Exception);
            lock (_lines)
            {
                _lines.Add(writer.ToString());
            }
        }

        public string Text
        {
            get
            {
                lock (_lines)
                {
                    return string.Join('\n', _lines);
                }
            }
        }
    }

    [Fact]
    public async Task ParcoursComplet_AucunNumeroNiEmailDansLeJournalTechnique()
    {
        var sink = new CapturingSink();
        await using var app = factory.WithWebHostBuilder(b =>
        {
            b.UseSetting("Features:RegistrationOpen", "true");
            b.ConfigureServices(s => s.AddSingleton<ILogEventSink>(sink));
        });
        var holderPhone = NewPhone();
        var relationPhone = NewPhone();
        var requesterPhone = NewPhone();
        var email = $"titulaire-{Guid.NewGuid():N}@exemple.test";

        // Inscription par le formulaire, avec e-mail.
        var holder = Browser(app);
        var form = await GetAsync(holder, "/inscription");
        var submit = await PostAsync(holder, "/inscription", form,
            ("Phone", holderPhone), ("FirstName", "Marie"), ("LastName", "Ngo"), ("City", "Yaoundé"), ("Email", email),
            ("ShowFirstName", "true"), ("AcceptTerms", "true"), ("TermsVersion", "1"), ("PrivacyVersion", "1"));
        var waiting = await holder.GetStringAsync(submit.Headers.Location);
        await SendWhatsAppAsync(holder, holderPhone, DisplayedCode(waiting));
        var registered = await PostAsync(holder, "/inscription/verifier", waiting);
        Assert.Equal(HttpStatusCode.Redirect, registered.StatusCode);

        // Cookie de session : __Host-, Secure, HttpOnly, SameSite=Lax.
        var cookie = registered.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("__Host-joignable=", StringComparison.Ordinal)).ToLowerInvariant();
        Assert.Contains("secure", cookie, StringComparison.Ordinal);
        Assert.Contains("httponly", cookie, StringComparison.Ordinal);
        Assert.Contains("samesite=lax", cookie, StringComparison.Ordinal);
        Assert.Contains("path=/", cookie, StringComparison.Ordinal);

        // Ajout d’un proche, acceptation depuis son numéro.
        var add = await GetAsync(holder, "/proches/ajouter");
        var added = await PostAsync(holder, "/proches/ajouter", add, ("FirstName", "Joseph"), ("LastName", "Ngo"), ("Phone", relationPhone), ("Kind", "Sibling"), ("Priority", "Last"));
        var invitation = WebUtility.HtmlDecode(await GetAsync(holder, added.Headers.Location!.OriginalString));
        var invitePath = new Uri(InviteUrl().Match(invitation).Groups[1].Value).AbsolutePath;
        var proche = Browser(app);
        var invitePage = await GetAsync(proche, invitePath);
        await PostAsync(proche, $"{invitePath}?handler=Accept", invitePage, ("Mode", "Direct"), ("Consent", "true"));
        await SendWhatsAppAsync(proche, relationPhone, DisplayedCode(await GetAsync(proche, "/invitation/verifier")));

        // Demandeur vérifié : demande et révélation.
        await using (var scope = app.Services.CreateAsyncScope())
        {
            var sp = scope.ServiceProvider;
            var user = sp.GetRequiredService<UserContacts>().NewUser(requesterPhone);
            sp.GetRequiredService<IUserRepository>().Add(user);
            var check = IdentityCheck.Submit(Guid.CreateVersion7(), user.Id, "Daniel", "Fouda", new string('a', 32), new string('b', 32), DateTimeOffset.UtcNow);
            check.Approve(Guid.NewGuid(), DateTimeOffset.UtcNow);
            sp.GetRequiredService<IIdentityCheckRepository>().Add(check);
            await sp.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
        }

        string token;
        await using (var scope = app.Services.CreateAsyncScope())
        {
            var hash = scope.ServiceProvider.GetRequiredService<ILookupHasher>().Hash(holderPhone);
            var db = scope.ServiceProvider.GetRequiredService<JoignableDbContext>();
            var userId = await db.Users.Where(u => u.PhoneHash == hash).Select(u => u.Id).SingleAsync();
            token = await db.Profiles.Where(p => p.UserId == userId).Select(p => p.PublicToken).SingleAsync();
        }

        var requester = Browser(app);
        await LogInAsync(requester, requesterPhone);
        var requestPage = await GetAsync(requester, $"/demande/{token}");
        var reveal = await PostAsync(requester, $"/demande/{token}", requestPage, ("Reason", "Medical"), ("ReasonText", "Malaise."), ("Oath", "true"));
        Assert.Contains(relationPhone, await TextAsync(reveal), StringComparison.Ordinal);
        Assert.True(reveal.Headers.CacheControl?.NoStore);

        // Export et page publique : no-store.
        Assert.True((await holder.GetAsync(new Uri("/reglages/export", UriKind.Relative))).Headers.CacheControl?.NoStore);
        Assert.True((await requester.GetAsync(new Uri($"/p/{token}", UriKind.Relative))).Headers.CacheControl?.NoStore);

        // Le journal technique du parcours ne contient ni numéro, ni adresse e-mail, ni code.
        var logs = sink.Text;
        Assert.NotEmpty(logs);
        foreach (var phone in new[] { holderPhone, relationPhone, requesterPhone })
        {
            Assert.DoesNotContain(phone[4..], logs, StringComparison.Ordinal);
        }

        Assert.DoesNotContain(email, logs, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("@exemple.test", logs, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotMatch(@"\+?237\d{9}", logs);
    }

    [Theory]
    [InlineData("/profil")]
    [InlineData("/proches")]
    [InlineData("/journal")]
    [InlineData("/reglages")]
    [InlineData("/reglages/export")]
    [InlineData("/recherche")]
    [InlineData("/verification-identite")]
    [InlineData("/admin")]
    public async Task PagesPrivees_SansSession_RenvoientALaConnexion(string path)
    {
        var response = await Browser(factory).GetAsync(new Uri(path, UriKind.Relative));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("https://localhost/connexion", response.Headers.Location?.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task PagesDuTitulaire_RefuseesAUnDemandeurSansProfil()
    {
        var phone = NewPhone();
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var user = scope.ServiceProvider.GetRequiredService<UserContacts>().NewUser(phone);
            user.AddRole(UserRole.Requester);
            scope.ServiceProvider.GetRequiredService<IUserRepository>().Add(user);
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
        }

        var browser = Browser(factory);
        await LogInAsync(browser, phone);

        foreach (var path in new[] { "/profil", "/proches", "/journal", "/reglages" })
        {
            Assert.Equal("/erreur/403", (await browser.GetAsync(new Uri(path, UriKind.Relative))).Headers.Location?.OriginalString);
        }
    }

    [GeneratedRegex("data-testid=\"invite-url\">([^<]+)<")]
    private static partial Regex InviteUrl();
}
