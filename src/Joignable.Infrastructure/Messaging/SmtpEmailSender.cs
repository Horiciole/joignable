using System.Net.Sockets;
using Joignable.Application.Abstractions;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;

namespace Joignable.Infrastructure.Messaging;

/// <summary>
/// Envoi par SMTP avec MailKit (JOI-005). Une connexion par e-mail : le volume du pilote est faible et
/// la file d’envoi (Outbox, JOI-019) espace déjà les envois. Ne journalise ni adresse ni contenu.
/// </summary>
public sealed partial class SmtpEmailSender(IOptions<SmtpOptions> options, ILogger<SmtpEmailSender> logger) : IEmailSender
{
    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);
        var settings = options.Value;

        var mime = Build(message, settings);
        using var client = new SmtpClient { Timeout = settings.TimeoutSeconds * 1000 };
        try
        {
            await client.ConnectAsync(settings.Host, settings.Port, ToSocketOptions(settings.Security), cancellationToken);
            if (!string.IsNullOrEmpty(settings.Username))
            {
                await client.AuthenticateAsync(settings.Username, settings.Password, cancellationToken);
            }

            await client.SendAsync(mime, cancellationToken);
            await client.DisconnectAsync(quit: true, cancellationToken);
            LogSent(logger, mime.MessageId ?? string.Empty);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (Classify(ex) is { } failure)
        {
            // Ni l’exception d’origine (elle cite les adresses refusées) ni l’adresse : seulement le type d’échec.
            LogFailed(logger, failure.Reason, failure.Transient);
            throw new EmailDeliveryException($"Échec de l’envoi SMTP : {failure.Reason}.", failure.Transient);
        }
    }

    internal static MimeMessage Build(EmailMessage message, SmtpOptions settings)
    {
        var mime = new MimeMessage();
        mime.From.Add(new MailboxAddress(settings.FromName, settings.FromAddress));
        mime.To.Add(MailboxAddress.Parse(message.To));
        mime.Subject = message.Subject;
        mime.Date = DateTimeOffset.UtcNow;
        var domain = settings.FromAddress[(settings.FromAddress.IndexOf('@', StringComparison.Ordinal) + 1)..];
        mime.MessageId = MimeKit.Utils.MimeUtils.GenerateMessageId(domain);
        // Message automatique : pas de réponse automatique (absences) en retour.
        mime.Headers.Add("Auto-Submitted", "auto-generated");

        var body = new BodyBuilder { TextBody = message.TextBody, HtmlBody = message.HtmlBody };
        mime.Body = body.ToMessageBody();
        return mime;
    }

    private static SecureSocketOptions ToSocketOptions(SmtpSecurity security) => security switch
    {
        SmtpSecurity.SslOnConnect => SecureSocketOptions.SslOnConnect,
        SmtpSecurity.StartTls => SecureSocketOptions.StartTls,
        SmtpSecurity.None => SecureSocketOptions.None,
        _ => throw new ArgumentOutOfRangeException(nameof(security)),
    };

    private static (string Reason, bool Transient)? Classify(Exception ex) => ex switch
    {
        SocketException or IOException or TimeoutException or OperationCanceledException => ("serveur injoignable", true),
        SslHandshakeException => ("négociation TLS refusée", false),
        AuthenticationException => ("authentification refusée", false),
        SmtpCommandException { ErrorCode: SmtpErrorCode.RecipientNotAccepted, StatusCode: var s } => ("destinataire refusé", (int)s is >= 400 and < 500),
        SmtpCommandException { StatusCode: var s } => ($"commande refusée ({(int)s})", (int)s is >= 400 and < 500),
        SmtpProtocolException or ServiceNotConnectedException or ServiceNotAuthenticatedException => ("erreur de protocole", true),
        ParseException or FormatException => ("adresse invalide", false),
        _ => null,
    };

    [LoggerMessage(Level = LogLevel.Information, Message = "E-mail envoyé {MessageId}")]
    private static partial void LogSent(ILogger logger, string messageId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "E-mail non envoyé : {Reason} (nouvel essai possible : {Transient})")]
    private static partial void LogFailed(ILogger logger, string reason, bool transient);
}
