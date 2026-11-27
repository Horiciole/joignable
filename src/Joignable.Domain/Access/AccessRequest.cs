using Joignable.Domain.Enums;

namespace Joignable.Domain.Access;

/// <summary>Demande d’accès (JOI-033) : motif, déclaration sur l’honneur, issue. Les contacts montrés sont dans <c>AccessLog</c>.</summary>
public sealed class AccessRequest
{
    public const int ReasonTextMaxLength = 500;

    private AccessRequest()
    {
    }

    public Guid Id { get; private set; }

    public Guid RequesterId { get; private set; }

    public Guid ProfileId { get; private set; }

    public AccessReason Reason { get; private set; }

    public string? ReasonText { get; private set; }

    public DateTimeOffset OathAcceptedAt { get; private set; }

    public AccessRequestOutcome Outcome { get; private set; }

    public DenyReason? DenyReason { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public static AccessRequest Create(Guid requesterId, Guid profileId, AccessReason reason, string? reasonText, DateTimeOffset now)
    {
        var text = string.IsNullOrWhiteSpace(reasonText) ? null : reasonText.Trim();
        return new AccessRequest
        {
            Id = Guid.CreateVersion7(now),
            RequesterId = requesterId,
            ProfileId = profileId,
            Reason = reason,
            ReasonText = text is { Length: > ReasonTextMaxLength } ? text[..ReasonTextMaxLength] : text,
            OathAcceptedAt = now,
            CreatedAt = now,
        };
    }

    public void Record(AccessDecision decision)
    {
        ArgumentNullException.ThrowIfNull(decision);
        (Outcome, DenyReason) = decision switch
        {
            AccessDecision.RevealOne => (AccessRequestOutcome.RevealOne, (DenyReason?)null),
            AccessDecision.Relay => (AccessRequestOutcome.Relay, null),
            AccessDecision.Deny d => (AccessRequestOutcome.Denied, d.Reason),
            _ => throw new ArgumentOutOfRangeException(nameof(decision)),
        };
    }
}

/// <summary>Recherche d’un profil par nom (JOI-032), gardée pour les quotas et la détection d’abus.</summary>
public sealed class ProfileSearch
{
    private ProfileSearch()
    {
    }

    public Guid Id { get; private set; }

    public Guid RequesterId { get; private set; }

    public DateTimeOffset At { get; private set; }

    public int ResultCount { get; private set; }

    public static ProfileSearch Create(Guid requesterId, int resultCount, DateTimeOffset now) =>
        new() { Id = Guid.CreateVersion7(now), RequesterId = requesterId, At = now, ResultCount = resultCount };
}
