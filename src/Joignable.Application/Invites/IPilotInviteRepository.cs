using Joignable.Domain.Invites;

namespace Joignable.Application.Invites;

public interface IPilotInviteRepository
{
    /// <remarks><c>code</c> : code saisi ; seule son empreinte part en base.</remarks>
    Task<PilotInvite?> FindByCodeAsync(string code, CancellationToken cancellationToken = default);

    void Add(PilotInvite invite);
}
