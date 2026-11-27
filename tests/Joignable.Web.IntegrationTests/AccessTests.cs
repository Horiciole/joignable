using System.Net;
using System.Net.Http.Headers;
using Joignable.Application.Abstractions;
using Joignable.Application.Audit;
using Joignable.Application.Identity;
using Joignable.Application.Outbox;
using Joignable.Application.Relations;
using Joignable.Application.Reports;
using Joignable.Application.Users;
using Joignable.Domain.Access;
using Joignable.Domain.Enums;
using Joignable.Domain.Identity;
using Joignable.Domain.Relations;
using Joignable.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using static Joignable.Web.IntegrationTests.TestFlows;

namespace Joignable.Web.IntegrationTests;

/// <summary>Jalon M4 et instruction (JOI-030 à JOI-038, JOI-041). Base propre à la classe.</summary>
public sealed class AccessTests(JoignableFactory factory) : IClassFixture<JoignableFactory>
{
    private IServiceProvider Services
    {
        get
        {
            _ = factory.Server;
            return factory.Services;
        }
    }

    private async Task<T> InScopeAsync<T>(Func<IServiceProvider, Task<T>> work)
    {
        await using var scope = Services.CreateAsyncScope();
        return await work(scope.ServiceProvider);
    }

    /// <summary>Demandeur dont l’identité est approuvée, connecté.</summary>
    private async Task<(Guid Id, string Phone, HttpClient Browser)> RequesterAsync(string firstName = "Daniel", string lastName = "Fouda")
    {
        var phone = NewPhone();
        var id = await InScopeAsync(async sp =>
        {
            var user = sp.GetRequiredService<UserContacts>().NewUser(phone);
            user.MarkPhoneVerified(DateTimeOffset.UtcNow);
            user.AddRole(UserRole.Requester);
            sp.GetRequiredService<IUserRepository>().Add(user);
            var check = IdentityCheck.Submit(Guid.CreateVersion7(), user.Id, firstName, lastName, new string('a', 32), new string('b', 32), DateTimeOffset.UtcNow);
            check.Approve(Guid.NewGuid(), DateTimeOffset.UtcNow);
            sp.GetRequiredService<IIdentityCheckRepository>().Add(check);
            await sp.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
            return user.Id;
        });
        var browser = Browser(factory);
        await LogInAsync(browser, phone);
        return (id, phone, browser);
    }

    private Task<Guid> AddValidatedRelationAsync(Guid profileId, string phone, int priority, string firstName, RelationMode mode = RelationMode.Direct, Guid? account = null) =>
        InScopeAsync(async sp =>
        {
            var id = Guid.CreateVersion7();
            var (phoneEnc, phoneHash, emailEnc) = sp.GetRequiredService<RelationContacts>().Encrypt(id, phone, null);
            var relation = Relation.Create(id, profileId, firstName, "Ngo", phoneEnc, phoneHash, emailEnc, RelationKind.Sibling, priority, DateTimeOffset.UtcNow);
            relation.RequestMode(mode, account);
            relation.Validate(VerificationChannel.WhatsApp, DateTimeOffset.UtcNow);
            sp.GetRequiredService<IRelationRepository>().Add(relation);
            await sp.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
            return id;
        });

    private static async Task<HttpResponseMessage> RequestAsync(HttpClient browser, string token, string? reason = "Unreachable", string? text = "Il ne répond plus depuis hier.", bool oath = true)
    {
        var page = await GetAsync(browser, $"/demande/{token}");
        var fields = new List<(string, string)>();
        if (reason is not null)
        {
            fields.Add(("Reason", reason));
        }

        if (text is not null)
        {
            fields.Add(("ReasonText", text));
        }

        if (oath)
        {
            fields.Add(("Oath", "true"));
        }

        return await PostAsync(browser, $"/demande/{token}", page, [.. fields]);
    }

    private static Task<HttpResponseMessage> NextAsync(HttpClient browser, string token, Guid requestId, string pageHtml, bool confirm) =>
        PostAsync(browser, $"/demande/{token}/Next?requestId={requestId}", pageHtml, confirm ? [("DidNotAnswer", "true")] : []);

    private Task<Guid> LatestRequestAsync(Guid requesterId) =>
        InScopeAsync(sp => sp.GetRequiredService<JoignableDbContext>().AccessRequests.Where(r => r.RequesterId == requesterId)
            .OrderByDescending(r => r.CreatedAt).Select(r => r.Id).FirstAsync());

    private static byte[] Png(int width = 64, int height = 48)
    {
        using var image = new Image<Rgba32>(width, height, new Rgba32(14, 107, 102));
        using var stream = new MemoryStream();
        image.SaveAsPng(stream);
        return stream.ToArray();
    }

    // ----- JOI-030, JOI-031 -----

    [Fact]
    public async Task DevenirDemandeur_NumeroPuisPieceDIdentiteChiffree()
    {
        await using var app = factory.WithWebHostBuilder(b => b.UseSetting("Features:RequesterSignupOpen", "true"));
        var browser = Browser(app);
        var phone = NewPhone();
        var form = await GetAsync(browser, "/demandeur");
        var start = await PostAsync(browser, "/demandeur", form, ("Phone", phone));
        var waiting = await browser.GetStringAsync(start.Headers.Location);
        await SendWhatsAppAsync(browser, phone, DisplayedCode(waiting));
        var done = await PostAsync(browser, "/demandeur/verifier", waiting, ("retour", "/"));
        Assert.StartsWith("/verification-identite", done.Headers.Location?.OriginalString, StringComparison.Ordinal);

        var page = await GetAsync(browser, "/verification-identite");
        using var content = new MultipartFormDataContent
        {
            { new StringContent(Token(page)), "__RequestVerificationToken" },
            { new StringContent("Daniel"), "FirstName" },
            { new StringContent("Fouda"), "LastName" },
            { new ByteArrayContent(Png()) { Headers = { ContentType = new MediaTypeHeaderValue("image/png") } }, "Document", "cni.png" },
            { new ByteArrayContent(Png(40, 40)) { Headers = { ContentType = new MediaTypeHeaderValue("image/png") } }, "Selfie", "selfie.png" },
        };
        var submitted = await browser.PostAsync(new Uri("/verification-identite", UriKind.Relative), content);
        Assert.Equal(HttpStatusCode.Redirect, submitted.StatusCode);
        Assert.Contains("En cours d’examen", WebUtility.HtmlDecode(await GetAsync(browser, "/verification-identite")), StringComparison.Ordinal);
        Assert.Contains("camera=(self)", submitted.Headers.GetValues("Permissions-Policy").Single(), StringComparison.Ordinal);

        await using var scope = app.Services.CreateAsyncScope();
        var sp = scope.ServiceProvider;
        var user = await sp.GetRequiredService<IUserRepository>().FindByPhoneAsync(phone);
        var check = await sp.GetRequiredService<IdentityService>().LatestAsync(user!.Id);
        Assert.Equal(IdentityCheckStatus.Submitted, check!.Status);
        var directory = Path.Combine(Path.GetTempPath(), "joignable-identity");
        var raw = await File.ReadAllBytesAsync(Path.Combine(directory, check.DocumentBlobKey + ".bin"));
        Assert.False(raw.AsSpan().IndexOf("PNG"u8) >= 0 || raw.AsSpan().IndexOf("JFIF"u8) >= 0, "Fichier en clair sur le disque");

        var adminId = Guid.NewGuid();
        var identities = sp.GetRequiredService<IdentityService>();
        var image = await identities.ReadFileAsync(adminId, check.Id, IdentityService.Document);
        Assert.Equal(0xFF, image![0]); // réencodée en JPEG
        Assert.True(await identities.ApproveAsync(adminId, check.Id));
        Assert.True(await identities.IsApprovedAsync(user.Id));
        var audit = await sp.GetRequiredService<JoignableDbContext>().AdminAuditLog.Where(e => e.TargetId == check.Id.ToString()).ToListAsync();
        Assert.Contains(audit, e => e.Action == "IdentityFileViewed" && e.AdminId == adminId);
        Assert.Contains(audit, e => e.Action == "IdentityApproved" && e.AdminId == adminId);
    }

    [Fact]
    public async Task PieceDIdentite_TexteDeguiseEnImageRefuse()
    {
        var (_, _, browser) = await RequesterAsync();
        var sanitizer = Services.GetRequiredService<IImageSanitizer>();

        Assert.Null(sanitizer.Sanitize("pas une image"u8.ToArray()));
        Assert.Null(sanitizer.Sanitize([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3]));
        Assert.NotNull(sanitizer.Sanitize(Png()));
        _ = browser;
    }

    [Fact]
    public async Task RefusDIdentite_TraceAvecAdministrateurDateEtMotif()
    {
        var (userId, _) = await CreateHolderAsync(Services, NewPhone());
        var adminId = Guid.NewGuid();
        await InScopeAsync(async sp =>
        {
            var identities = sp.GetRequiredService<IdentityService>();
            Assert.Equal(IdentitySubmitResult.Submitted, await identities.SubmitAsync(userId, "Awa", "Ngo", Png(), Png()));
            var check = await identities.LatestAsync(userId);
            Assert.True(await identities.RejectAsync(adminId, check!.Id, "Photo floue."));
            var entry = await sp.GetRequiredService<JoignableDbContext>().AdminAuditLog.SingleAsync(e => e.Action == "IdentityRejected" && e.TargetId == check.Id.ToString());
            Assert.Equal(adminId, entry.AdminId);
            Assert.Equal("Photo floue.", entry.Reason);
            Assert.True(entry.At > DateTimeOffset.UtcNow.AddMinutes(-1));
            return 0;
        });
    }

    // ----- JOI-033, JOI-034 -----

    [Fact]
    public async Task Demande_NonConnecteOuNonVerifie_EnvoyeALaBonneEtape()
    {
        var (_, profile) = await CreateHolderAsync(Services, NewPhone());
        var anonymous = Browser(factory);
        Assert.StartsWith("/demandeur?retour=", (await anonymous.GetAsync(new Uri($"/demande/{profile.PublicToken}", UriKind.Relative))).Headers.Location?.OriginalString, StringComparison.Ordinal);

        var holderPhone = NewPhone();
        await CreateHolderAsync(Services, holderPhone);
        var unverified = Browser(factory);
        await LogInAsync(unverified, holderPhone);
        Assert.StartsWith("/verification-identite?retour=", (await unverified.GetAsync(new Uri($"/demande/{profile.PublicToken}", UriKind.Relative))).Headers.Location?.OriginalString, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync(new Uri("/demande/inconnu", UriKind.Relative))).StatusCode);
    }

    [Fact]
    public async Task Demande_ChaqueIssueASonMessage()
    {
        var (_, empty) = await CreateHolderAsync(Services, NewPhone());
        var (_, _, browser) = await RequesterAsync();

        Assert.Contains("Choisissez un motif", await TextAsync(await RequestAsync(browser, empty.PublicToken, reason: null)), StringComparison.Ordinal);
        Assert.Contains("Choisissez un motif", await TextAsync(await RequestAsync(browser, empty.PublicToken, oath: false)), StringComparison.Ordinal);
        Assert.Contains("Choisissez un motif", await TextAsync(await RequestAsync(browser, empty.PublicToken, reason: "Other", text: null)), StringComparison.Ordinal);
        Assert.Contains("Aucun proche n’a encore confirmé", await TextAsync(await RequestAsync(browser, empty.PublicToken)), StringComparison.Ordinal);

        Assert.Equal("Votre identité doit d’abord être vérifiée.", Pages.Access.RequestModel.DenyMessage(DenyReason.IdentityRequired));
        Assert.Contains("suspendu", Pages.Access.RequestModel.DenyMessage(DenyReason.AccountSuspended), StringComparison.Ordinal);

        // Quota d’un compte neuf : 2 demandes par jour (la 2ᵉ passe, la 3ᵉ est refusée).
        await RequestAsync(browser, empty.PublicToken);
        Assert.Contains("nombre de demandes autorisées", await TextAsync(await RequestAsync(browser, empty.PublicToken)), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Revelation_JournalAvantNumero_NotificationEtEmail_ContactSuivantSurConfirmation()
    {
        var holderEmail = $"titulaire-{Guid.NewGuid():N}@exemple.test";
        var (holderId, profile) = await CreateHolderAsync(Services, NewPhone(), "Marie", verifiedEmail: holderEmail);
        var first = NewPhone();
        var second = NewPhone();
        await AddValidatedRelationAsync(profile.Id, first, 1, "Joseph");
        await AddValidatedRelationAsync(profile.Id, second, 2, "Aïcha");
        var (requesterId, _, browser) = await RequesterAsync();

        var response = await RequestAsync(browser, profile.PublicToken);
        var html = await TextAsync(response);
        Assert.Contains("Contact prioritaire", html, StringComparison.Ordinal);
        Assert.Contains("Joseph Ngo", html, StringComparison.Ordinal);
        Assert.Contains(first, html, StringComparison.Ordinal);
        Assert.DoesNotContain(second, html, StringComparison.Ordinal);
        Assert.True(response.Headers.CacheControl?.NoStore);

        var requestId = await LatestRequestAsync(requesterId);
        var log = await InScopeAsync(sp => sp.GetRequiredService<IAccessLogQueries>().ListForRequestAsync(requestId));
        Assert.Equal(AccessAction.RevealOne, Assert.Single(log).Action);

        // Sans confirmation : pas de second contact.
        var refused = await TextAsync(await NextAsync(browser, profile.PublicToken, requestId, html, confirm: false));
        Assert.DoesNotContain(second, refused, StringComparison.Ordinal);
        var next = await TextAsync(await NextAsync(browser, profile.PublicToken, requestId, html, confirm: true));
        Assert.Contains(second, next, StringComparison.Ordinal);
        Assert.Contains("Aïcha Ngo", next, StringComparison.Ordinal);

        await InScopeAsync(async sp =>
        {
            var db = sp.GetRequiredService<JoignableDbContext>();
            var entries = await db.AccessLog.Where(e => e.RequestId == requestId).OrderBy(e => e.Id).ToListAsync();
            Assert.Equal([AccessAction.RevealOne, AccessAction.RevealNext], entries.Select(e => e.Action));
            Assert.Equal(2, await db.Notifications.CountAsync(n => n.UserId == holderId && n.Kind == NotificationKind.AccessOccurred));
            Assert.True(await db.Outbox.AnyAsync(m => m.Template == "Notification"));
            Assert.True((await sp.GetRequiredService<IAuditChainVerifier>().VerifyAsync(AuditJournal.AccessLog)).IsIntact);
            return 0;
        });
    }

    [Fact]
    public async Task JournalImpossibleAEcrire_RienNEstMontre()
    {
        var (_, profile) = await CreateHolderAsync(Services, NewPhone());
        var relationPhone = NewPhone();
        await AddValidatedRelationAsync(profile.Id, relationPhone, 1, "Joseph");
        var (_, requesterPhone, _) = await RequesterAsync();
        await using var broken = factory.WithWebHostBuilder(b => b.ConfigureServices(s =>
        {
            s.RemoveAll<IAuditLog>();
            s.AddScoped<IAuditLog, FailingAuditLog>();
        }));
        var browser = Browser(broken);
        await LogInAsync(browser, requesterPhone);

        var response = await RequestAsync(browser, profile.PublicToken);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.DoesNotContain(relationPhone, await TextAsync(response), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Relais_DemandeTransmiseAuCompteDuProche()
    {
        var (_, profile) = await CreateHolderAsync(Services, NewPhone(), "Marie");
        var relationPhone = NewPhone();
        var (relationAccount, _) = await CreateHolderAsync(Services, relationPhone, "Joseph");
        await AddValidatedRelationAsync(profile.Id, relationPhone, 1, "Joseph", RelationMode.Relay, relationAccount);
        var (requesterId, requesterPhone, browser) = await RequesterAsync("Daniel", "Fouda");

        var html = await TextAsync(await RequestAsync(browser, profile.PublicToken));
        Assert.Contains("Demande transmise", html, StringComparison.Ordinal);
        Assert.DoesNotContain(relationPhone, html, StringComparison.Ordinal);

        var requestId = await LatestRequestAsync(requesterId);
        var relationBrowser = Browser(factory);
        await LogInAsync(relationBrowser, relationPhone);
        var relay = await TextAsync(await relationBrowser.GetAsync(new Uri($"/relais/{requestId}", UriKind.Relative)));
        Assert.Contains("Daniel Fouda cherche à joindre Marie", relay, StringComparison.Ordinal);
        Assert.Contains(requesterPhone, relay, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync(new Uri($"/relais/{requestId}", UriKind.Relative))).StatusCode);
    }

    [Fact]
    public async Task ProcheRetire_NApparaitPlusDansAucuneDecision()
    {
        var (holderId, profile) = await CreateHolderAsync(Services, NewPhone());
        var withdrawn = NewPhone();
        var relationId = await AddValidatedRelationAsync(profile.Id, withdrawn, 1, "Joseph");
        await InScopeAsync(sp => sp.GetRequiredService<RelationService>().WithdrawByHolderAsync(holderId, relationId));
        var (_, _, browser) = await RequesterAsync();

        var html = await TextAsync(await RequestAsync(browser, profile.PublicToken));

        Assert.Contains("Aucun proche n’a encore confirmé", html, StringComparison.Ordinal);
        Assert.DoesNotContain(withdrawn, html, StringComparison.Ordinal);
    }

    // ----- JOI-032 -----

    [Fact]
    public async Task Recherche_ExacteSeulement()
    {
        var unique = $"Mbarga{Guid.NewGuid():N}"[..14];
        await CreateHolderAsync(Services, NewPhone(), "Évélyne", unique);
        var (_, _, browser) = await RequesterAsync();
        var page = await GetAsync(browser, "/recherche");

        var partial = await TextAsync(await PostAsync(browser, "/recherche", page, ("LastName", unique[..6]), ("FirstName", "Evelyne"), ("City", "Yaounde")));
        var firstOnly = await TextAsync(await PostAsync(browser, "/recherche", page, ("FirstName", "Evelyne")));
        var exact = await TextAsync(await PostAsync(browser, "/recherche", page, ("LastName", unique.ToUpperInvariant()), ("FirstName", "evelyne"), ("City", "YAOUNDÉ")));

        Assert.Contains("Aucun profil ne correspond", partial, StringComparison.Ordinal);
        Assert.Contains("Aucun profil ne correspond", firstOnly, StringComparison.Ordinal);
        Assert.Contains("Faire une demande", exact, StringComparison.Ordinal);
        Assert.Contains("Évélyne", exact, StringComparison.Ordinal);
    }

    // ----- JOI-036, JOI-037, JOI-038, JOI-041 -----

    [Fact]
    public async Task Journal_SignalementPuisSanction()
    {
        var holderPhone = NewPhone();
        var (holderId, profile) = await CreateHolderAsync(Services, holderPhone, "Marie");
        await AddValidatedRelationAsync(profile.Id, NewPhone(), 1, "Joseph");
        var (requesterId, _, requester) = await RequesterAsync("Daniel", "Fouda");
        await RequestAsync(requester, profile.PublicToken, reason: "Medical", text: "Malaise.");

        var holder = Browser(factory);
        await LogInAsync(holder, holderPhone);
        Assert.Contains("class=\"badge\"", await GetAsync(holder, "/profil"), StringComparison.Ordinal);
        var journal = WebUtility.HtmlDecode(await GetAsync(holder, "/journal"));
        Assert.Contains("Daniel Fouda", journal, StringComparison.Ordinal);
        Assert.Contains("Motif : urgence médicale", journal, StringComparison.Ordinal);
        Assert.Contains("Contact consulté : Joseph Ngo.", journal, StringComparison.Ordinal);
        Assert.Contains("btn--danger", journal, StringComparison.Ordinal);
        Assert.DoesNotContain("class=\"badge\"", await GetAsync(holder, "/profil"), StringComparison.Ordinal);

        var logId = long.Parse(System.Text.RegularExpressions.Regex.Match(journal, "/signalement/([0-9]+)").Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        var (_, _, stranger) = await RequesterAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync(new Uri($"/signalement/{logId}", UriKind.Relative))).StatusCode);
        var form = await GetAsync(holder, $"/signalement/{logId}");
        Assert.Contains("btn--danger", form, StringComparison.Ordinal);
        var sent = await PostAsync(holder, $"/signalement/{logId}", form, ("Text", "Ma famille n’a jamais été prévenue, ce motif est faux."));
        Assert.Contains("Votre signalement est enregistré", await TextAsync(sent), StringComparison.Ordinal);

        var adminId = Guid.NewGuid();
        await InScopeAsync(async sp =>
        {
            var reports = sp.GetRequiredService<ReportService>();
            var report = Assert.Single(await reports.ListOpenAsync(), r => r.AccessLogId == logId);
            Assert.True(await reports.DecideAsync(adminId, report.Id, upheld: true, Sanction.Suspension, "Motif inventé, confirmé par les proches."));
            var db = sp.GetRequiredService<JoignableDbContext>();
            Assert.Equal(UserStatus.Suspended, (await db.Users.SingleAsync(u => u.Id == requesterId)).Status);
            var audit = await db.AdminAuditLog.SingleAsync(e => e.Action == "ReportUpheld" && e.TargetId == report.Id.ToString());
            Assert.Equal(adminId, audit.AdminId);
            Assert.Contains("Motif inventé", audit.Reason, StringComparison.Ordinal);
            Assert.True(await db.Notifications.AnyAsync(n => n.UserId == holderId && n.Message.Contains("jugé fondé")));
            return 0;
        });

        // Le demandeur suspendu perd sa session à la requête suivante.
        Assert.NotEqual(HttpStatusCode.OK, (await requester.GetAsync(new Uri($"/demande/{profile.PublicToken}", UriKind.Relative))).StatusCode);
    }

    [Fact]
    public void GabaritsDEmail_SansNumeroNiNomDeProche()
    {
        var templates = Services.GetServices<IEmailTemplate>().ToList();
        Assert.Contains(templates, t => t.Name == "Notification");
        foreach (var template in templates)
        {
            foreach (var kind in Enum.GetValues<NotificationKind>())
            {
                var email = template.Render(new Dictionary<string, string> { ["kind"] = kind.ToString(), ["link"] = "/journal" });
                foreach (var text in new[] { email.Subject, email.TextBody })
                {
                    Assert.DoesNotContain("Joseph", text, StringComparison.Ordinal);
                    Assert.False(OutboxWriter.LooksLikeContact(text), $"{template.Name}/{kind} : {text}");
                }
            }
        }
    }

    private sealed class FailingAuditLog : IAuditLog
    {
        public Task<long> AppendAccessAsync(AccessLogRecord record, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("Journal indisponible (test).");

        public Task<long> AppendAdminAsync(AdminAuditRecord record, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("Journal indisponible (test).");
    }
}
