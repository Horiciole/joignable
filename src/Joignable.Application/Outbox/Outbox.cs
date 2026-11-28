using System.Text.Json;
using System.Text.RegularExpressions;
using Joignable.Application.Abstractions;
using Joignable.Domain.Enums;
using Joignable.Domain.Outbox;

namespace Joignable.Application.Outbox;

public interface IOutboxRepository
{
    void Add(OutboxMessage message);

    /// <summary>Messages en attente dont l’heure d’essai est passée, les plus anciens d’abord.</summary>
    Task<IReadOnlyList<OutboxMessage>> ListDueAsync(DateTimeOffset now, int limit, CancellationToken cancellationToken = default);

    Task<int> CountSentSinceAsync(OutboxChannel channel, DateTimeOffset since, CancellationToken cancellationToken = default);
}

/// <summary>Réglages de la file d’envoi (section <c>Outbox</c>).</summary>
public sealed class OutboxSettings
{
    public const string SectionName = "Outbox";

    /// <summary>Quota horaire de la boîte d’envoi (offre LWS) : au-delà, les envois attendent l’heure suivante.</summary>
    public int MaxEmailsPerHour { get; set; } = 100;

    /// <summary>Messages traités au plus par passage (toutes les 15 secondes).</summary>
    public int BatchSize { get; set; } = 20;
}

/// <summary>
/// Mise en file d’un e-mail. N’enregistre rien : le message part avec l’unité de travail de l’appelant,
/// donc seulement si l’opération qui le déclenche est enregistrée.
/// </summary>
public sealed partial class OutboxWriter(
    IOutboxRepository outbox, IFieldEncryptor encryptor, EmailTemplateRegistry templates, IClock clock)
{
    public const string ToColumn = nameof(OutboxMessage.ToEnc);

    public OutboxMessage EnqueueEmail(string to, string template, IReadOnlyDictionary<string, string>? data = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(to);
        if (!templates.Contains(template))
        {
            throw new ArgumentException($"Gabarit d’e-mail inconnu : {template}.", nameof(template));
        }

        data ??= new Dictionary<string, string>();
        foreach (var (key, value) in data)
        {
            // Les liens locaux (jetons) ne sont pas des coordonnées : un jeton peut contenir des chiffres à la suite.
            if (!(key == "link" && value.StartsWith('/')) && key != "anchor" && LooksLikeContact(value))
            {
                // Filet de sécurité : les données d’un gabarit sont stockées en clair.
                throw new ArgumentException($"La donnée « {key} » ressemble à une coordonnée : interdit dans un gabarit.", nameof(data));
            }
        }

        var now = clock.UtcNow;
        var id = Guid.CreateVersion7(now);
        var message = OutboxMessage.Create(
            id, OutboxChannel.Email, encryptor.Encrypt(to.Trim(), id, ToColumn), template,
            JsonSerializer.Serialize(data), now);
        outbox.Add(message);
        return message;
    }

    /// <summary>Une adresse e-mail, ou au moins 8 chiffres à la suite (espaces et séparateurs ignorés).</summary>
    public static bool LooksLikeContact(string? value) =>
        value is not null && (value.Contains('@', StringComparison.Ordinal) || PhoneLike().IsMatch(value));

    [GeneratedRegex(@"\+?\d(?:[\s.\-]?\d){7,}")]
    private static partial Regex PhoneLike();
}

/// <summary>Bilan d’un passage d’envoi. Les identifiants abandonnés servent à l’alerte.</summary>
public sealed record OutboxDispatchResult(int Sent, int Retried, IReadOnlyList<Guid> Abandoned, bool QuotaReached);

/// <summary>
/// Envoi des e-mails dus (spécifications §10) : reprises après 1, 5 puis 30 minutes, abandon ensuite
/// (ou tout de suite si l’erreur est définitive), respect du quota horaire de la boîte d’envoi.
/// </summary>
public sealed class OutboxDispatcher(
    IOutboxRepository outbox,
    IUnitOfWork unitOfWork,
    IFieldEncryptor encryptor,
    EmailTemplateRegistry templates,
    IEmailSender sender,
    OutboxSettings settings,
    IClock clock)
{
    public async Task<OutboxDispatchResult> DispatchDueAsync(CancellationToken cancellationToken = default)
    {
        var now = clock.UtcNow;
        var due = await outbox.ListDueAsync(now, settings.BatchSize, cancellationToken);
        if (due.Count == 0)
        {
            return new OutboxDispatchResult(0, 0, [], false);
        }

        var sentLastHour = await outbox.CountSentSinceAsync(OutboxChannel.Email, now.AddHours(-1), cancellationToken);
        int sent = 0, retried = 0;
        var abandoned = new List<Guid>();

        foreach (var message in due)
        {
            if (sentLastHour >= settings.MaxEmailsPerHour)
            {
                return new OutboxDispatchResult(sent, retried, abandoned, QuotaReached: true);
            }

            if (message.Channel != OutboxChannel.Email)
            {
                // Les notifications ne passent jamais par SMS (spécifications §10).
                message.RegisterFailure(clock.UtcNow, "canal non pris en charge", transient: false);
                abandoned.Add(message.Id);
                await unitOfWork.SaveChangesAsync(cancellationToken);
                continue;
            }

            try
            {
                var to = encryptor.Decrypt(message.ToEnc, message.Id, OutboxWriter.ToColumn);
                var data = JsonSerializer.Deserialize<Dictionary<string, string>>(message.Payload) ?? [];
                var email = templates.Get(message.Template).Render(data);
                await sender.SendAsync(new EmailMessage(to, email.Subject, email.TextBody, email.HtmlBody), cancellationToken);
                message.MarkSent(clock.UtcNow);
                sent++;
                sentLastHour++;
            }
            catch (EmailDeliveryException ex)
            {
                if (message.RegisterFailure(clock.UtcNow, Reason(ex), ex.IsTransient))
                {
                    abandoned.Add(message.Id);
                }
                else
                {
                    retried++;
                }
            }
            catch (Exception ex) when (ex is KeyNotFoundException or JsonException or System.Security.Cryptography.CryptographicException)
            {
                // Gabarit retiré, données illisibles ou clé perdue : un nouvel essai n’y changerait rien.
                message.RegisterFailure(clock.UtcNow, ex.GetType().Name, transient: false);
                abandoned.Add(message.Id);
            }

            // Enregistré message par message : un arrêt brutal ne renvoie pas ce qui est déjà parti.
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return new OutboxDispatchResult(sent, retried, abandoned, false);
    }

    private static string Reason(EmailDeliveryException ex) =>
        ex.Message.StartsWith("Échec de l’envoi SMTP : ", StringComparison.Ordinal)
            ? ex.Message["Échec de l’envoi SMTP : ".Length..].TrimEnd('.')
            : ex.Message;
}
