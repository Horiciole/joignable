using System.Net;
using Joignable.Application.Abstractions;
using Joignable.Application.Audit;
using Joignable.Application.Identity;
using Joignable.Application.Users;
using Joignable.Domain.Access;
using Joignable.Domain.Enums;
using Joignable.Infrastructure.Jobs;
using Joignable.Infrastructure.Persistence;
using Joignable.Infrastructure.WhatsApp;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using static Joignable.Web.IntegrationTests.TestFlows;

namespace Joignable.Web.IntegrationTests;

/// <summary>Anti-abus (JOI-043), conservation et intégrité des journaux (JOI-044). Base propre à la classe.</summary>
public sealed class HardeningTests(JoignableFactory factory) : IClassFixture<JoignableFactory>
{
    private IServiceProvider Services
    {
        get
        {
            _ = factory.Server;
            return factory.Services;
        }
    }

    private WebApplicationFactory<Program> At(LoginTests.TestTimeProvider time, params (string Key, string Value)[] settings) =>
        factory.WithWebHostBuilder(b =>
        {
            foreach (var (key, value) in settings)
            {
                b.UseSetting(key, value);
            }

            b.ConfigureServices(s =>
            {
                s.RemoveAll<TimeProvider>();
                s.AddSingleton<TimeProvider>(time);
            });
        });

    private async Task<Guid> SuperAdminAsync()
    {
        await using var scope = Services.CreateAsyncScope();
        var admin = scope.ServiceProvider.GetRequiredService<UserContacts>().NewUser(NewPhone());
        admin.AddRole(UserRole.SuperAdmin);
        scope.ServiceProvider.GetRequiredService<IUserRepository>().Add(admin);
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
        return admin.Id;
    }

    private async Task<List<string>> NotificationsAsync(Guid userId)
    {
        await using var scope = Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<JoignableDbContext>().Notifications
            .Where(n => n.UserId == userId).Select(n => n.Message).ToListAsync();
    }

    // ----- JOI-043 : limites, captcha, détection, lecture seule -----

    [Fact]
    public async Task PagesPubliques_TrenteRequetesParMinute()
    {
        await using var app = factory.WithWebHostBuilder(_ => { });
        var browser = Browser(app);
        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < 31; i++)
        {
            statuses.Add((await browser.GetAsync(new Uri("/p/inconnu", UriKind.Relative))).StatusCode);
        }

        Assert.All(statuses.Take(30), s => Assert.Equal(HttpStatusCode.NotFound, s));
        Assert.Equal(HttpStatusCode.TooManyRequests, statuses[30]);
    }

    [Fact]
    public async Task Webhook_SixCentsRequetesParMinute()
    {
        await using var app = factory.WithWebHostBuilder(_ => { });
        var client = Browser(app);
        var body = WhatsAppPayload.BuildTextMessage(NewPhone(), "x", "wamid.limite");
        HttpStatusCode last = HttpStatusCode.OK;
        for (var i = 0; i < 601; i++)
        {
            using var content = new ByteArrayContent(body);
            content.Headers.Add(WhatsAppSignature.HeaderName, "sha256=00");
            last = (await client.PostAsync(new Uri("/webhooks/whatsapp", UriKind.Relative), content)).StatusCode;
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, last);
    }

    [Fact]
    public async Task CodesIntrouvables_CaptchaAuDelaDuSeuil()
    {
        await using var app = At(new LoginTests.TestTimeProvider(), ("Captcha:NotFoundThreshold", "3"), ("Captcha:Provider", "Simulated"));
        var (_, profile) = await CreateHolderAsync(Services, NewPhone());
        var browser = Browser(app);
        for (var i = 0; i < 3; i++)
        {
            Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync(new Uri($"/c/ZZZZZZZ{i + 2}", UriKind.Relative))).StatusCode);
        }

        var blocked = await browser.GetAsync(new Uri($"/c/{profile.ShortCode}", UriKind.Relative));
        Assert.Equal(HttpStatusCode.TooManyRequests, blocked.StatusCode);
        Assert.Contains("vous n’êtes pas un robot", await TextAsync(blocked), StringComparison.Ordinal);

        var page = await GetAsync(browser, "/c");
        var solved = await PostAsync(browser, "/c", page, ("Code", profile.ShortCode), ("captcha", "simulated-pass"));
        Assert.Equal($"/p/{profile.PublicToken}", solved.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task Detection_MemeMotifSurPlusieursProfils_SignalementSystemeUneSeuleFois()
    {
        var adminId = await SuperAdminAsync();
        var requesterId = await SeedRequestsAsync(AccessReason.Unreachable, AbuseDetectionJob.SameReasonProfiles, DateTimeOffset.UtcNow.AddHours(-2));
        var job = Services.GetRequiredService<AbuseDetectionJob>();

        Assert.True(await job.RunOnceAsync());
        Assert.True(await job.RunOnceAsync());

        await using var scope = Services.CreateAsyncScope();
        var reports = await scope.ServiceProvider.GetRequiredService<JoignableDbContext>().Reports.Where(r => r.SubjectUserId == requesterId).ToListAsync();
        var report = Assert.Single(reports);
        Assert.Equal(ReportAuthorKind.System, report.AuthorKind);
        Assert.Contains("même motif", report.Text, StringComparison.Ordinal);
        Assert.Contains(await NotificationsAsync(adminId), m => m.StartsWith("Signalement automatique", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Detection_RafaleNocturne()
    {
        var night = new DateTimeOffset(DateTimeOffset.UtcNow.Date, TimeSpan.Zero).AddHours(1).AddMinutes(30); // 2 h 30 au Cameroun
        if (night > DateTimeOffset.UtcNow)
        {
            night = night.AddDays(-1);
        }

        var requesterId = await SeedRequestsAsync(AccessReason.Other, AbuseDetectionJob.NightRequests, night, sameProfile: true);
        await Services.GetRequiredService<AbuseDetectionJob>().RunOnceAsync();

        await using var scope = Services.CreateAsyncScope();
        var report = await scope.ServiceProvider.GetRequiredService<JoignableDbContext>().Reports.SingleAsync(r => r.SubjectUserId == requesterId);
        Assert.Contains("la nuit", report.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Detection_CompteNeufQuiChercheBeaucoup()
    {
        var requesterId = await SeedRequestsAsync(AccessReason.Other, 0, DateTimeOffset.UtcNow);
        await using (var scope = Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<JoignableDbContext>();
            for (var i = 0; i < AbuseDetectionJob.NewAccountSearches; i++)
            {
                db.ProfileSearches.Add(ProfileSearch.Create(requesterId, 0, DateTimeOffset.UtcNow.AddMinutes(-i)));
            }

            await db.SaveChangesAsync();
        }

        await Services.GetRequiredService<AbuseDetectionJob>().RunOnceAsync();

        await using var check = Services.CreateAsyncScope();
        var report = await check.ServiceProvider.GetRequiredService<JoignableDbContext>().Reports.SingleAsync(r => r.SubjectUserId == requesterId);
        Assert.Contains("recherches", report.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task LectureSeule_EcrituresRefuseesLectureEtSantePossibles()
    {
        await using var app = factory.WithWebHostBuilder(b => b.UseSetting("Features:ReadOnlyMode", "true"));
        var browser = Browser(app);
        var page = await GetAsync(browser, "/connexion");

        var post = await PostAsync(browser, "/connexion", page, ("Phone", NewPhone()));
        var webhook = await browser.PostAsync(new Uri("/webhooks/whatsapp", UriKind.Relative), new StringContent("{}"));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, post.StatusCode);
        Assert.Contains("momentanément en lecture seule", await TextAsync(post), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, webhook.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync(new Uri("/sante", UriKind.Relative))).StatusCode);
    }

    /// <summary>Demandeur (compte neuf) avec <paramref name="count"/> demandes au même motif, sur des profils distincts.</summary>
    private async Task<Guid> SeedRequestsAsync(AccessReason reason, int count, DateTimeOffset at, bool sameProfile = false)
    {
        var requester = await CreateHolderAsync(Services, NewPhone());
        Domain.Profiles.Profile? shared = null;
        await using var scope = Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<JoignableDbContext>();
        for (var i = 0; i < count; i++)
        {
            var profile = sameProfile ? shared ??= (await CreateHolderAsync(Services, NewPhone())).Profile : (await CreateHolderAsync(Services, NewPhone())).Profile;
            var request = AccessRequest.Create(requester.UserId, profile.Id, reason, "x", at.AddMinutes(i));
            request.Record(new AccessDecision.Deny(DenyReason.NoContact));
            db.AccessRequests.Add(request);
        }

        await db.SaveChangesAsync();
        return requester.UserId;
    }

    // ----- JOI-044 : conservation et intégrité -----

    [Fact]
    public async Task LigneModifieeALaMain_DetecteeParLaVerificationHebdomadaire()
    {
        var adminId = await SuperAdminAsync();
        long id;
        await using (var scope = Services.CreateAsyncScope())
        {
            id = await scope.ServiceProvider.GetRequiredService<IAuditLog>().AppendAccessAsync(
                new AccessLogRecord(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), null, AccessAction.RevealOne, null, null));
        }

        Assert.True(await Services.GetRequiredService<ChainVerificationJob>().RunOnceAsync());
        Assert.DoesNotContain(await NotificationsAsync(adminId), m => m.Contains("rompue", StringComparison.Ordinal));

        await using (var connection = new NpgsqlConnection(factory.AdminConnectionString))
        {
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand($"UPDATE \"AccessLog\" SET \"Action\" = 'Relay' WHERE \"Id\" = {id}", connection);
            await command.ExecuteNonQueryAsync();
        }

        await Services.GetRequiredService<ChainVerificationJob>().RunOnceAsync();
        Assert.Contains(await NotificationsAsync(adminId), m => m.Contains($"rompue à la ligne {id}", StringComparison.Ordinal));

        // Remise en état pour les autres tests de la classe.
        await using var fix = new NpgsqlConnection(factory.AdminConnectionString);
        await fix.OpenAsync();
        await using var restore = new NpgsqlCommand($"UPDATE \"AccessLog\" SET \"Action\" = 'RevealOne' WHERE \"Id\" = {id}", fix);
        await restore.ExecuteNonQueryAsync();
    }

    [Fact]
    public async Task Purge_JournauxDePlusDUnAn_PointDeControlePuisChaineToujoursIntacte()
    {
        var past = new LoginTests.TestTimeProvider();
        past.Advance(TimeSpan.FromDays(-400));
        await using (var then = At(past))
        await using (var scope = then.Services.CreateAsyncScope())
        {
            var log = scope.ServiceProvider.GetRequiredService<IAuditLog>();
            for (var i = 0; i < 3; i++)
            {
                await log.AppendAccessAsync(new AccessLogRecord(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), null, AccessAction.RevealOne, null, null));
            }
        }

        await using (var scope = Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<IAuditLog>().AppendAccessAsync(
                new AccessLogRecord(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), null, AccessAction.RevealOne, null, null));
        }

        Assert.True(await Services.GetRequiredService<AuditPurgeJob>().RunOnceAsync());

        await using var check = Services.CreateAsyncScope();
        var db = check.ServiceProvider.GetRequiredService<JoignableDbContext>();
        Assert.False(await db.AccessLog.AnyAsync(e => e.At < DateTimeOffset.UtcNow.AddDays(-365)));
        var checkpoint = await db.AuditCheckpoints.OrderByDescending(c => c.LastId).FirstAsync(c => c.Journal == "AccessLog");
        var report = await check.ServiceProvider.GetRequiredService<IAuditChainVerifier>()
            .VerifyAsync(AuditJournal.AccessLog, new AuditChainAnchor(checkpoint.LastId, checkpoint.RowHash));
        Assert.True(report.IsIntact);
        Assert.True(report.RowsChecked >= 1);
    }

    [Fact]
    public async Task Conservation_PiecesEchuesEffaceesEtProfilsSupprimesPurges()
    {
        var (holderId, profile) = await CreateHolderAsync(Services, NewPhone());
        Guid checkId;
        string documentKey;
        await using (var scope = Services.CreateAsyncScope())
        {
            var identities = scope.ServiceProvider.GetRequiredService<IdentityService>();
            var png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==");
            Assert.Equal(IdentitySubmitResult.Submitted, await identities.SubmitAsync(holderId, "Awa", "Ngo", png, png));
            var check = await identities.LatestAsync(holderId);
            (checkId, documentKey) = (check!.Id, check.DocumentBlobKey!);
            await scope.ServiceProvider.GetRequiredService<ProfileService>().DeleteAsync(holderId);
        }

        var later = new LoginTests.TestTimeProvider();
        later.Advance(TimeSpan.FromDays(366));
        await using var app = At(later);
        Assert.True(await app.Services.GetRequiredService<RetentionJob>().RunOnceAsync());

        await using var verify = Services.CreateAsyncScope();
        var db = verify.ServiceProvider.GetRequiredService<JoignableDbContext>();
        var purged = await db.IdentityChecks.SingleAsync(c => c.Id == checkId);
        Assert.Null(purged.DocumentBlobKey);
        Assert.False(File.Exists(Path.Combine(Path.GetTempPath(), "joignable-identity", documentKey + ".bin")));
        Assert.False(await db.Profiles.AnyAsync(p => p.Id == profile.Id));
    }

    [Fact]
    public async Task Ancrage_DerniereEmpreinteEnvoyeeAuSuperAdministrateur()
    {
        string email = $"admin-{Guid.NewGuid():N}@exemple.test";
        await using (var scope = Services.CreateAsyncScope())
        {
            var contacts = scope.ServiceProvider.GetRequiredService<UserContacts>();
            var admin = contacts.NewUser(NewPhone());
            admin.AddRole(UserRole.SuperAdmin);
            contacts.SetEmail(admin, email);
            admin.MarkEmailVerified(DateTimeOffset.UtcNow);
            scope.ServiceProvider.GetRequiredService<IUserRepository>().Add(admin);
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
            await scope.ServiceProvider.GetRequiredService<IAuditLog>().AppendAdminAsync(new AdminAuditRecord(admin.Id, "Test", "User", null, null));
        }

        await Services.GetRequiredService<RetentionJob>().RunOnceAsync();

        await using var check = Services.CreateAsyncScope();
        var message = await check.ServiceProvider.GetRequiredService<JoignableDbContext>().Outbox
            .Where(m => m.Template == AuditAnchorTemplate.TemplateName).OrderByDescending(m => m.CreatedAt).FirstAsync();
        Assert.Matches("\"anchorAdmin\":\\s*\"[0-9a-f]{64}\"", message.Payload);
    }
}
