using Joignable.Application.Abstractions;
using Joignable.Application.Outbox;
using Joignable.Domain.Enums;
using Joignable.Domain.Outbox;
using Joignable.Application.Verifications;
using Joignable.Infrastructure.Jobs;
using Joignable.Infrastructure.Messaging;
using Joignable.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Joignable.Web.IntegrationTests;

/// <summary>
/// Outbox et tâches planifiées (JOI-019). Base et serveur SMTP propres à cette classe : les tests
/// avancent l’horloge et envoient des e-mails, ce qui gênerait les autres.
/// </summary>
public sealed class OutboxTests(JoignableFactory factory, MailpitFixture mailpit)
    : IClassFixture<JoignableFactory>, IClassFixture<MailpitFixture>
{
    private static string NewRecipient() => $"titulaire-{Guid.NewGuid():N}@exemple.test";

    /// <summary>Une « instance » de l’application, avec son horloge et son serveur SMTP réglables.</summary>
    private sealed class Instance(WebApplicationFactory<Program> app, TestClock clock, SwitchableSender sender) : IAsyncDisposable
    {
        public IServiceProvider Services => app.Services;

        public TestClock Clock => clock;

        public SwitchableSender Sender => sender;

        public ValueTask DisposeAsync() => app.DisposeAsync();
    }

    private Instance Start(int? maxPerHour = null)
    {
        var clock = new TestClock();
        var sender = new SwitchableSender(mailpit.Host, mailpit.SmtpPort);
        var app = factory.WithWebHostBuilder(b =>
        {
            if (maxPerHour is { } max)
            {
                b.UseSetting("Outbox:MaxEmailsPerHour", max.ToString(System.Globalization.CultureInfo.InvariantCulture));
            }

            b.ConfigureServices(s =>
            {
                s.RemoveAll<IClock>();
                s.AddSingleton<IClock>(clock);
                s.RemoveAll<IEmailSender>();
                s.AddSingleton<IEmailSender>(sender);
            });
        });
        _ = app.Server;
        return new Instance(app, clock, sender);
    }

    private static async Task<Guid> EnqueueAsync(Instance instance, string to)
    {
        await using var scope = instance.Services.CreateAsyncScope();
        var message = scope.ServiceProvider.GetRequiredService<OutboxWriter>().EnqueueEmail(to, TestEmailTemplate.TemplateName);
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
        return message.Id;
    }

    private static async Task<OutboxMessage> ReloadAsync(Instance instance, Guid id)
    {
        await using var scope = instance.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<JoignableDbContext>().Outbox.AsNoTracking().SingleAsync(m => m.Id == id);
    }

    private static Task<bool> RunOutboxAsync(Instance instance) =>
        instance.Services.GetRequiredService<OutboxDispatchJob>().RunOnceAsync();

    [Fact]
    public async Task ServeurSmtpIndisponiblePuisRetabli_LEmailFinitParPartir()
    {
        await using var instance = Start();
        var to = NewRecipient();
        var id = await EnqueueAsync(instance, to);

        instance.Sender.Port = 1; // serveur injoignable
        Assert.True(await RunOutboxAsync(instance));
        var failed = await ReloadAsync(instance, id);
        Assert.Equal(OutboxStatus.Pending, failed.Status);
        Assert.Equal(1, failed.Attempts);
        Assert.Equal("serveur injoignable", failed.LastError);
        Assert.Equal(instance.Clock.UtcNow.AddMinutes(1), failed.NextAttemptAt, TimeSpan.FromSeconds(1));

        instance.Sender.Port = mailpit.SmtpPort; // rétabli, mais l’essai n’est pas encore dû
        await RunOutboxAsync(instance);
        Assert.Equal(OutboxStatus.Pending, (await ReloadAsync(instance, id)).Status);

        instance.Clock.Advance(TimeSpan.FromMinutes(1));
        await RunOutboxAsync(instance);

        var sent = await ReloadAsync(instance, id);
        Assert.Equal(OutboxStatus.Sent, sent.Status);
        Assert.NotNull(sent.SentAt);
        var message = Assert.Single(await mailpit.WaitForAsync(to));
        Assert.Equal("Joignable : e-mail d’essai", message.Subject);
    }

    [Fact]
    public async Task ServeurToujoursIndisponible_AbandonApresTroisReprises()
    {
        await using var instance = Start();
        var id = await EnqueueAsync(instance, NewRecipient());
        instance.Sender.Port = 1;

        await RunOutboxAsync(instance);
        foreach (var delay in OutboxMessage.RetryDelays)
        {
            instance.Clock.Advance(delay);
            await RunOutboxAsync(instance);
        }

        var message = await ReloadAsync(instance, id);
        Assert.Equal(OutboxStatus.Failed, message.Status);
        Assert.Equal(4, message.Attempts);
    }

    [Fact]
    public async Task QuotaHoraire_LesEnvoisEnTropAttendent()
    {
        int alreadySent;
        await using (var probe = Start())
        await using (var scope = probe.Services.CreateAsyncScope())
        {
            alreadySent = await scope.ServiceProvider.GetRequiredService<IOutboxRepository>()
                .CountSentSinceAsync(OutboxChannel.Email, probe.Clock.UtcNow.AddHours(-1));
        }

        await using var instance = Start(maxPerHour: alreadySent + 2);
        var ids = new List<Guid>();
        for (var i = 0; i < 3; i++)
        {
            ids.Add(await EnqueueAsync(instance, NewRecipient()));
        }

        await RunOutboxAsync(instance);

        var statuses = new List<OutboxStatus>();
        foreach (var id in ids)
        {
            statuses.Add((await ReloadAsync(instance, id)).Status);
        }

        Assert.Equal(2, statuses.Count(s => s == OutboxStatus.Sent));
        Assert.Equal(1, statuses.Count(s => s == OutboxStatus.Pending));

        // Une heure plus tard, le reste part.
        instance.Clock.Advance(TimeSpan.FromHours(1));
        await RunOutboxAsync(instance);
        foreach (var id in ids)
        {
            Assert.Equal(OutboxStatus.Sent, (await ReloadAsync(instance, id)).Status);
        }
    }

    [Fact]
    public async Task DeuxInstances_NExecutentPasLaMemeTacheEnMemeTemps()
    {
        await using var first = Start();
        await using var second = Start();
        var job = second.Services.GetRequiredService<OutboxDispatchJob>();

        await using (var scope = first.Services.CreateAsyncScope())
        {
            var held = await scope.ServiceProvider.GetRequiredService<PostgresJobLock>().TryAcquireAsync(job.LockKey, CancellationToken.None);
            Assert.NotNull(held);
            await using (held)
            {
                Assert.False(await job.RunOnceAsync());
                Assert.True(await second.Services.GetRequiredService<ExpirationJob>().RunOnceAsync()); // autre verrou
            }
        }

        Assert.True(await job.RunOnceAsync());
    }

    [Fact]
    public async Task PassagesSimultanes_UnSeulTravailleALaFois()
    {
        await using var first = Start();
        await using var second = Start();
        var ids = new List<Guid>();
        for (var i = 0; i < 6; i++)
        {
            ids.Add(await EnqueueAsync(first, NewRecipient()));
        }

        SwitchableSender.ResetConcurrency();
        var results = await Task.WhenAll(
            Enumerable.Range(0, 6).Select(i => (i % 2 == 0 ? first : second).Services.GetRequiredService<OutboxDispatchJob>().RunOnceAsync()));

        Assert.Contains(true, results);
        Assert.Equal(1, SwitchableSender.MaxConcurrent);
        foreach (var id in ids)
        {
            // Chaque e-mail part une seule fois, quelle que soit l’instance qui l’a envoyé.
            Assert.Equal(OutboxStatus.Sent, (await ReloadAsync(first, id)).Status);
        }
    }

    [Fact]
    public async Task Expiration_PasseLesVerificationsEchuesAExpired()
    {
        await using var instance = Start();
        Guid id;
        await using (var scope = instance.Services.CreateAsyncScope())
        {
            var started = await scope.ServiceProvider.GetRequiredService<VerificationService>()
                .StartAsync(VerificationPurpose.Register, null, $"+23767{Random.Shared.Next(1_000_000, 9_999_999)}");
            id = started!.Verification.Id;
        }

        instance.Clock.Advance(VerificationService.Lifetime + TimeSpan.FromMinutes(1));
        Assert.True(await instance.Services.GetRequiredService<ExpirationJob>().RunOnceAsync());

        await using (var scope = instance.Services.CreateAsyncScope())
        {
            var verification = await scope.ServiceProvider.GetRequiredService<IVerificationRepository>().FindByIdAsync(id);
            Assert.Equal(VerificationStatus.Expired, verification!.Status);
        }
    }

    [Fact]
    public async Task DonneesAvecCoordonnees_RefuseesALaMiseEnFile()
    {
        await using var instance = Start();
        await using var scope = instance.Services.CreateAsyncScope();
        var writer = scope.ServiceProvider.GetRequiredService<OutboxWriter>();

        Assert.Throws<ArgumentException>(() => writer.EnqueueEmail(
            NewRecipient(), TestEmailTemplate.TemplateName, new Dictionary<string, string> { ["proche"] = "+237670000001" }));
        Assert.Throws<ArgumentException>(() => writer.EnqueueEmail(NewRecipient(), "GabaritInconnu"));
    }

    [Fact]
    public async Task Destinataire_ChiffreEnBase()
    {
        await using var instance = Start();
        var to = NewRecipient();
        var id = await EnqueueAsync(instance, to);

        var message = await ReloadAsync(instance, id);
        Assert.DoesNotContain(System.Text.Encoding.UTF8.GetBytes(to), new[] { message.ToEnc }, ByteArrayComparer.Instance);
        Assert.False(message.ToEnc.AsSpan().IndexOf(System.Text.Encoding.UTF8.GetBytes("@exemple.test")) >= 0);

        // Nettoyage : ne pas laisser de message en attente aux autres tests de la classe.
        await RunOutboxAsync(instance);
    }

    private sealed class ByteArrayComparer : IEqualityComparer<byte[]>
    {
        public static readonly ByteArrayComparer Instance = new();

        public bool Equals(byte[]? x, byte[]? y) => x.AsSpan().SequenceEqual(y);

        public int GetHashCode(byte[] obj) => obj.Length;
    }

    internal sealed class TestClock : IClock
    {
        private DateTimeOffset _now = DateTimeOffset.UtcNow;

        public DateTimeOffset UtcNow => _now;

        public void Advance(TimeSpan by) => _now += by;
    }

    /// <summary>Envoi SMTP réel vers Mailpit, dont on peut couper le port ; compte les envois simultanés.</summary>
    internal sealed class SwitchableSender(string host, int port) : IEmailSender
    {
        // Partagé entre les « instances » : mesure les envois simultanés, toutes instances confondues.
        private static int _current;
        private static int _maxConcurrent;

        public int Port { get; set; } = port;

        public static int MaxConcurrent => Volatile.Read(ref _maxConcurrent);

        public static void ResetConcurrency() => Volatile.Write(ref _maxConcurrent, 0);

        public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
        {
            var current = Interlocked.Increment(ref _current);
            int seen;
            while (current > (seen = Volatile.Read(ref _maxConcurrent))
                && Interlocked.CompareExchange(ref _maxConcurrent, current, seen) != seen)
            {
            }

            try
            {
                var options = Options.Create(new SmtpOptions
                {
                    Host = host,
                    Port = Port,
                    Security = SmtpSecurity.None,
                    FromAddress = "ne-pas-repondre@joignable.test",
                    TimeoutSeconds = 5,
                });
                await new SmtpEmailSender(options, NullLogger<SmtpEmailSender>.Instance).SendAsync(message, cancellationToken);
            }
            finally
            {
                Interlocked.Decrement(ref _current);
            }
        }
    }
}
