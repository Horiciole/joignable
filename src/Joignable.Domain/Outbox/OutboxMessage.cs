using Joignable.Domain.Enums;

namespace Joignable.Domain.Outbox;

/// <summary>
/// Message en attente d’envoi (spécifications §4 et §10). Le destinataire est chiffré, les données du
/// gabarit ne contiennent aucune coordonnée. Enregistré dans la même transaction que l’opération qui le
/// déclenche : il part même si le serveur d’envoi est en panne à ce moment-là.
/// </summary>
public sealed class OutboxMessage
{
    /// <summary>Délais avant chaque nouvel essai : 1, 5 puis 30 minutes ; ensuite, abandon et alerte.</summary>
    public static readonly IReadOnlyList<TimeSpan> RetryDelays =
        [TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(30)];

    private OutboxMessage()
    {
    }

    public Guid Id { get; private set; }

    public OutboxChannel Channel { get; private set; }

    /// <summary>Destinataire chiffré (identifiant de ligne et colonne en données authentifiées).</summary>
    public byte[] ToEnc { get; private set; } = [];

    /// <summary>Nom du gabarit, par exemple <c>AccessOccurred</c>.</summary>
    public string Template { get; private set; } = string.Empty;

    /// <summary>Données du gabarit en JSON, sans coordonnées.</summary>
    public string Payload { get; private set; } = "{}";

    public OutboxStatus Status { get; private set; }

    /// <summary>Essais échoués.</summary>
    public int Attempts { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset NextAttemptAt { get; private set; }

    public DateTimeOffset? SentAt { get; private set; }

    /// <summary>Type du dernier échec (« serveur injoignable »…), jamais d’adresse.</summary>
    public string? LastError { get; private set; }

    public static OutboxMessage Create(
        Guid id, OutboxChannel channel, byte[] toEnc, string template, string payload, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(toEnc);
        ArgumentException.ThrowIfNullOrWhiteSpace(template);
        ArgumentNullException.ThrowIfNull(payload);

        return new OutboxMessage
        {
            Id = id,
            Channel = channel,
            ToEnc = toEnc,
            Template = template,
            Payload = payload,
            Status = OutboxStatus.Pending,
            CreatedAt = now,
            NextAttemptAt = now,
        };
    }

    /// <summary>Destinataire rechiffré avec la clé courante (rotation).</summary>
    public void ReplaceRecipientCiphertext(byte[] toEnc)
    {
        ArgumentNullException.ThrowIfNull(toEnc);
        ToEnc = toEnc;
    }

    public void MarkSent(DateTimeOffset now)
    {
        Status = OutboxStatus.Sent;
        SentAt = now;
        LastError = null;
    }

    /// <summary>
    /// Échec d’un essai. Renvoie vrai si le message est abandonné : erreur définitive, ou essais épuisés.
    /// </summary>
    public bool RegisterFailure(DateTimeOffset now, string reason, bool transient)
    {
        Attempts++;
        LastError = reason.Length > 200 ? reason[..200] : reason;

        if (!transient || Attempts > RetryDelays.Count)
        {
            Status = OutboxStatus.Failed;
            return true;
        }

        NextAttemptAt = now + RetryDelays[Attempts - 1];
        return false;
    }
}
