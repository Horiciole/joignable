using Joignable.Domain.Verifications;

namespace Joignable.Application.Verifications;

public interface IVerificationRepository
{
    Task<Verification?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Message déjà traité ? (idempotence du webhook).</summary>
    Task<bool> ProviderMessageExistsAsync(string providerMessageId, CancellationToken cancellationToken = default);

    /// <summary>Vérifications en attente et non expirées pour ce numéro, la plus récente d’abord.</summary>
    /// <remarks><c>phoneE164</c> : numéro déjà normalisé ; seule son empreinte part en base.</remarks>
    Task<IReadOnlyList<Verification>> ListOpenForPhoneAsync(
        string phoneE164, DateTimeOffset now, CancellationToken cancellationToken = default);

    /// <summary>Nombre de vérifications créées pour ce numéro depuis <paramref name="since"/> (plafond horaire).</summary>
    Task<int> CountCreatedForPhoneSinceAsync(
        string phoneE164, DateTimeOffset since, CancellationToken cancellationToken = default);

    /// <summary>Passe à <c>Expired</c> les vérifications en attente arrivées à échéance ; renvoie leur nombre.</summary>
    Task<int> ExpireDueAsync(DateTimeOffset now, CancellationToken cancellationToken = default);

    /// <summary>SMS envoyés (vérifications par SMS créées) depuis <paramref name="since"/>, pour un numéro ou pour tous.</summary>
    Task<int> CountSmsSinceAsync(byte[]? phoneHash, DateTimeOffset since, CancellationToken cancellationToken = default);

    void Add(Verification verification);
}
