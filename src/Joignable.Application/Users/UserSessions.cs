using Joignable.Application.Abstractions;
using Joignable.Domain.Enums;

namespace Joignable.Application.Users;

/// <summary>
/// Oubli immédiat de l’état de session mis en cache pour un utilisateur (spécifications §5 : cache d’une
/// minute). Sans cet appel, les autres instances le voient au plus tard une minute après.
/// </summary>
public interface IUserSessionInvalidator
{
    void Invalidate(Guid userId);
}

/// <summary>Gestes qui coupent les sessions d’un utilisateur, effectifs dès sa requête suivante.</summary>
public sealed class UserSessions(IUserRepository users, IUnitOfWork unitOfWork, IUserSessionInvalidator invalidator)
{
    /// <summary>« Se déconnecter de tous les appareils ».</summary>
    public async Task SignOutEverywhereAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await users.FindByIdAsync(userId, cancellationToken)
            ?? throw new InvalidOperationException("Utilisateur introuvable.");
        user.RotateSecurityStamp();
        await unitOfWork.SaveChangesAsync(cancellationToken);
        invalidator.Invalidate(userId);
    }

    /// <summary>Suspension, bannissement ou réactivation (instruction des signalements, JOI-041).</summary>
    public async Task ChangeStatusAsync(Guid userId, UserStatus status, CancellationToken cancellationToken = default)
    {
        var user = await users.FindByIdAsync(userId, cancellationToken)
            ?? throw new InvalidOperationException("Utilisateur introuvable.");
        user.ChangeStatus(status);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        invalidator.Invalidate(userId);
    }
}
