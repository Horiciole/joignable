using Joignable.Domain.Invites;

namespace Joignable.Application.Invites;

public interface IPilotInviteRepository
{
    /// <summary>Lecture seule (non suivie) : la consommation passe par <see cref="TryConsumeAsync"/>.</summary>
    /// <remarks><c>code</c> : code normalisé par <see cref="PilotInviteCode.Normalize"/> ; seule son empreinte part en base.</remarks>
    Task<PilotInvite?> FindByCodeAsync(string code, CancellationToken cancellationToken = default);

    /// <summary>
    /// Consomme le code en une seule instruction <c>UPDATE … WHERE "UsedAt" IS NULL</c> :
    /// de deux appels simultanés, un seul réussit. S’exécute immédiatement (hors <c>SaveChanges</c>),
    /// dans la transaction courante s’il y en a une ; l’utilisateur doit déjà exister en base.
    /// </summary>
    Task<bool> TryConsumeAsync(string code, Guid userId, DateTimeOffset now, CancellationToken cancellationToken = default);

    void Add(PilotInvite invite);
}
