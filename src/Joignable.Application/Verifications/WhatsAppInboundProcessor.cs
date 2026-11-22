using Joignable.Application.Abstractions;

namespace Joignable.Application.Verifications;

/// <summary>Message texte reçu par le webhook : identifiant, expéditeur tel que WhatsApp le donne, texte.</summary>
public sealed record InboundWhatsAppMessage(string ProviderMessageId, string? From, string? Text);

/// <summary>Issue du traitement, seule information journalisée avec l’identifiant du message.</summary>
public enum InboundOutcome
{
    /// <summary>Le code correspond à une vérification ouverte de ce numéro : elle passe à <c>Verified</c>.</summary>
    Verified,

    /// <summary>Message déjà traité (rediffusion) : rien n’est fait.</summary>
    AlreadyProcessed,

    /// <summary>Expéditeur absent ou numéro invalide.</summary>
    InvalidSender,

    /// <summary>Aucune vérification ouverte pour ce numéro, y compris un bon code envoyé d’un autre numéro.</summary>
    NoOpenVerification,

    /// <summary>Mauvais code depuis le bon numéro : un essai compté.</summary>
    WrongCode,
}

/// <summary>
/// Fait correspondre un message WhatsApp entrant à une vérification en attente (spécifications §6,
/// étapes 5 et 6). Ne répond jamais au message et ne lit ni ne renvoie son contenu ailleurs.
/// </summary>
public sealed class WhatsAppInboundProcessor(
    IVerificationRepository verifications,
    IUnitOfWork unitOfWork,
    IPhoneNormalizer phoneNormalizer,
    ISecretHasher secretHasher,
    IEnumerable<IVerificationEffect> effects,
    IClock clock)
{
    public async Task<InboundOutcome> ProcessAsync(InboundWhatsAppMessage message, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentException.ThrowIfNullOrWhiteSpace(message.ProviderMessageId);

        if (await verifications.ProviderMessageExistsAsync(message.ProviderMessageId, cancellationToken))
        {
            return InboundOutcome.AlreadyProcessed;
        }

        // WhatsApp donne le numéro sans « + » (« 2376… ») : on le remet avant de normaliser.
        var from = message.From?.Trim();
        if (string.IsNullOrEmpty(from)
            || !phoneNormalizer.TryNormalize(from.StartsWith('+') ? from : "+" + from, out var phone))
        {
            return InboundOutcome.InvalidSender;
        }

        var now = clock.UtcNow;
        var open = await verifications.ListOpenForPhoneAsync(phone, now, cancellationToken);
        if (open.Count == 0)
        {
            return InboundOutcome.NoOpenVerification;
        }

        var candidates = VerificationCode.ExtractCandidates(message.Text);
        var match = open.FirstOrDefault(v => candidates.Any(c => secretHasher.Verify(c, v.CodeHash)));
        if (match is null)
        {
            // Essai compté sur la plus récente : c’est celle que la page affiche.
            open[0].RegisterFailedAttempt(now);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return InboundOutcome.WrongCode;
        }

        if (!match.TryVerify(message.ProviderMessageId, now))
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return InboundOutcome.NoOpenVerification;
        }

        foreach (var effect in effects.Where(e => e.Purpose == match.Purpose))
        {
            await effect.ApplyAsync(match, cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return InboundOutcome.Verified;
    }
}
