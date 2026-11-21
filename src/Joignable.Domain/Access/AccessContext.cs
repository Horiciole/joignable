using Joignable.Domain.Enums;

namespace Joignable.Domain.Access;

/// <summary>Une relation validée du profil, telle que vue par le service de décision.</summary>
public sealed record RelationCandidate(Guid Id, int Priority, RelationMode Mode);

/// <summary>
/// Tout ce dont le service de décision a besoin, sans accès à la base.
/// Il est construit par la couche Application à partir des données persistées.
/// </summary>
public sealed record AccessContext
{
    /// <summary>Statut du compte du demandeur.</summary>
    public required UserStatus RequesterStatus { get; init; }

    /// <summary>Vrai si la pièce d’identité du demandeur est approuvée.</summary>
    public required bool IdentityApproved { get; init; }

    /// <summary>Catégorie du motif ; nulle si le demandeur n’en a pas choisi.</summary>
    public AccessReason? Reason { get; init; }

    /// <summary>Explication libre du motif.</summary>
    public string? ReasonText { get; init; }

    /// <summary>Vrai si la déclaration sur l’honneur a été cochée.</summary>
    public required bool OathAccepted { get; init; }

    /// <summary>Vrai si les quotas du demandeur sont dépassés (voir <see cref="QuotaPolicy"/>).</summary>
    public required bool QuotaExceeded { get; init; }

    /// <summary>Relations validées du profil, dans n’importe quel ordre.</summary>
    public required IReadOnlyCollection<RelationCandidate> ValidatedRelations { get; init; }

    /// <summary>Relations déjà montrées ou relayées pour cette demande.</summary>
    public IReadOnlyCollection<Guid> AlreadyShown { get; init; } = [];

    /// <summary>Vrai si le demandeur confirme que le contact précédent n’a pas répondu.</summary>
    public bool PreviousDidNotAnswer { get; init; }

    /// <summary>Nombre maximal de contacts par demande (3 au départ, à calibrer).</summary>
    public int MaxContactsPerRequest { get; init; } = 3;
}
