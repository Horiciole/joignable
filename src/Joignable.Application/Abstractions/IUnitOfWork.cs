namespace Joignable.Application.Abstractions;

/// <summary>Enregistre en une transaction les changements suivis par les dépôts.</summary>
public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Exécute <paramref name="work"/> dans une transaction : tout ce qu’il enregistre (y compris les mises à jour
    /// directes en base) est validé si <c>Commit</c> est vrai, annulé sinon ou en cas d’exception.
    /// </summary>
    Task<T> InTransactionAsync<T>(Func<CancellationToken, Task<(T Result, bool Commit)>> work, CancellationToken cancellationToken = default);
}
