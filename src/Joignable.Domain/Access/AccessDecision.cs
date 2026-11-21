namespace Joignable.Domain.Access;

/// <summary>Raison d’un refus d’accès à un contact.</summary>
public enum DenyReason
{
    IdentityRequired,
    AccountSuspended,
    InvalidRequest,
    QuotaExceeded,
    NoContact,

    /// <summary>Le nombre maximal de contacts par demande est atteint (règle 8).</summary>
    ContactLimitReached,
}

/// <summary>
/// Résultat du service de décision : refus, relais ou révélation d’un seul contact.
/// Un particulier n’obtient jamais plus d’un contact par décision.
/// </summary>
public abstract record AccessDecision
{
    private AccessDecision() { }

    public sealed record Deny(DenyReason Reason) : AccessDecision;

    public sealed record Relay(Guid RelationId) : AccessDecision;

    public sealed record RevealOne(Guid RelationId) : AccessDecision;
}
