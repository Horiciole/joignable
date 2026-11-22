namespace Joignable.Application.Abstractions;

/// <summary>Enregistre en une transaction les changements suivis par les dépôts.</summary>
public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
