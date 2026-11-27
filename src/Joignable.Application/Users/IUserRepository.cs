using Joignable.Domain.Users;

namespace Joignable.Application.Users;

/// <summary>
/// Accès aux comptes. Les recherches prennent la coordonnée normalisée et ne la transmettent
/// à la base que sous forme d’empreinte.
/// </summary>
public interface IUserRepository
{
    Task<User?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <remarks><c>phoneE164</c> : numéro déjà normalisé par <c>IPhoneNormalizer</c>.</remarks>
    Task<User?> FindByPhoneAsync(string phoneE164, CancellationToken cancellationToken = default);

    /// <remarks><c>email</c> : adresse déjà normalisée par <see cref="EmailNormalizer"/>.</remarks>
    Task<User?> FindByEmailAsync(string email, CancellationToken cancellationToken = default);

    /// <summary>Comptes actifs ayant ce rôle (alertes au super administrateur).</summary>
    Task<List<User>> ListByRoleAsync(Domain.Enums.UserRole role, CancellationToken cancellationToken = default);

    void Add(User user);
}
