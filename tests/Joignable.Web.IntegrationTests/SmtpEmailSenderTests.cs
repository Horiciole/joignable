using System.ComponentModel.DataAnnotations;
using Joignable.Application.Abstractions;
using Joignable.Infrastructure;
using Joignable.Infrastructure.Messaging;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Joignable.Web.IntegrationTests;

/// <summary>Envoi SMTP (JOI-005), vers un vrai serveur de capture.</summary>
public sealed class SmtpEmailSenderTests(MailpitFixture mailpit) : IClassFixture<MailpitFixture>
{
    private static string NewRecipient() => $"titulaire-{Guid.NewGuid():N}@exemple.test";

    private SmtpOptions Options(int? port = null) => new()
    {
        Host = mailpit.Host,
        Port = port ?? mailpit.SmtpPort,
        Security = SmtpSecurity.None,
        FromAddress = "ne-pas-repondre@joignable.test",
        FromName = "Joignable",
        TimeoutSeconds = 5,
    };

    private static SmtpEmailSender Sender(SmtpOptions options, ListLogger? logger = null) =>
        new(Microsoft.Extensions.Options.Options.Create(options), logger ?? new ListLogger());

    [Fact]
    public async Task Email_ArriveAvecTexteHtmlEtExpediteur()
    {
        var to = NewRecipient();

        await Sender(Options()).SendAsync(
            new EmailMessage(to, "Un accès a eu lieu", "Consultez votre journal.", "<p>Consultez votre journal.</p>"),
            CancellationToken.None);

        var summary = Assert.Single(await mailpit.WaitForAsync(to));
        var message = await mailpit.MessageAsync(summary.Id);
        Assert.Equal("Un accès a eu lieu", message.Subject);
        Assert.Equal("ne-pas-repondre@joignable.test", message.From.Address);
        Assert.Contains("Consultez votre journal.", message.Text, StringComparison.Ordinal);
        Assert.Contains("<p>Consultez votre journal.</p>", message.Html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ServeurInjoignable_EchecTemporaireSansAdresse()
    {
        var to = NewRecipient();
        var logger = new ListLogger();

        var ex = await Assert.ThrowsAsync<EmailDeliveryException>(() =>
            Sender(Options(port: 1), logger).SendAsync(new EmailMessage(to, "Sujet secret", "Corps secret"), CancellationToken.None));

        Assert.True(ex.IsTransient);
        Assert.Null(ex.InnerException);
        Assert.DoesNotContain(to, ex.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(to, logger.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("secret", logger.Text, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task EnvoiReussi_JournalSansAdresseNiContenu()
    {
        var to = NewRecipient();
        var logger = new ListLogger();

        await Sender(Options(), logger).SendAsync(new EmailMessage(to, "Sujet secret", "Corps secret"), CancellationToken.None);

        Assert.Contains("E-mail envoyé", logger.Text, StringComparison.Ordinal);
        Assert.DoesNotContain(to, logger.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("secret", logger.Text, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("smtp.exemple.test", SmtpSecurity.None, "ne-pas-repondre@joignable.test", false)]
    [InlineData("localhost", SmtpSecurity.None, "ne-pas-repondre@joignable.test", true)]
    [InlineData("127.0.0.1", SmtpSecurity.None, "ne-pas-repondre@joignable.test", true)]
    [InlineData("smtp.exemple.test", SmtpSecurity.SslOnConnect, "ne-pas-repondre@joignable.test", true)]
    [InlineData("smtp.exemple.test", SmtpSecurity.StartTls, "", false)]
    [InlineData("", SmtpSecurity.None, "", true)]
    public void Options_TlsObligatoireHorsBoucleLocale(string host, SmtpSecurity security, string from, bool valid)
    {
        var options = new SmtpOptions { Host = host, Security = security, FromAddress = from };
        var results = new List<ValidationResult>();

        Assert.Equal(valid, Validator.TryValidateObject(options, new ValidationContext(options), results, validateAllProperties: true));
    }

    [Fact]
    public void Options_UtilisateurSansMotDePasse_Refuse()
    {
        var options = new SmtpOptions { Host = "smtp.exemple.test", FromAddress = "a@b.test", Username = "a@b.test" };
        Assert.False(Validator.TryValidateObject(options, new ValidationContext(options), [], validateAllProperties: true));
    }

    [Theory]
    [InlineData("", typeof(NullEmailSender))]
    [InlineData("smtp.exemple.test", typeof(SmtpEmailSender))]
    public void Injection_ChoisitLExpediteurSelonLaConfiguration(string host, Type expected)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Smtp:Host"] = host,
            ["Smtp:FromAddress"] = "ne-pas-repondre@joignable.test",
        }).Build();
        var services = new ServiceCollection().AddLogging().AddSingleton<IConfiguration>(configuration);
        services.AddJoignableInfrastructure(configuration);
        using var provider = services.BuildServiceProvider();

        Assert.IsType(expected, provider.GetRequiredService<IEmailSender>());
    }

    private sealed class ListLogger : ILogger<SmtpEmailSender>
    {
        private readonly List<string> _lines = [];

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

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            lock (_lines)
            {
                _lines.Add(formatter(state, exception) + " " + exception);
            }
        }
    }
}
