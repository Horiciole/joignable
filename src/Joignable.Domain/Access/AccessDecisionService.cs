using Joignable.Domain.Enums;

namespace Joignable.Domain.Access;

public interface IAccessDecisionService
{
    AccessDecision Decide(AccessContext context);
}

/// <summary>
/// Service pur qui traduit la section 6 du cahier des charges (tableau de la section 7 des
/// spécifications). Les règles sont évaluées dans l’ordre ; la première qui s’applique gagne.
/// </summary>
public sealed class AccessDecisionService : IAccessDecisionService
{
    public AccessDecision Decide(AccessContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        // 1. Demandeur suspendu ou banni.
        if (context.RequesterStatus != UserStatus.Active)
        {
            return new AccessDecision.Deny(DenyReason.AccountSuspended);
        }

        // 2. Identité non approuvée.
        if (!context.IdentityApproved)
        {
            return new AccessDecision.Deny(DenyReason.IdentityRequired);
        }

        // 3. Motif vide ou déclaration non cochée.
        if (!HasValidReason(context) || !context.OathAccepted)
        {
            return new AccessDecision.Deny(DenyReason.InvalidRequest);
        }

        // 4. Quota dépassé (l’alerte à la modération est émise par l’appelant).
        if (context.QuotaExceeded)
        {
            return new AccessDecision.Deny(DenyReason.QuotaExceeded);
        }

        // 5. Aucune relation validée.
        if (context.ValidatedRelations.Count == 0)
        {
            return new AccessDecision.Deny(DenyReason.NoContact);
        }

        // 8. Contact suivant : confirmation d’absence de réponse et plafond par demande.
        var alreadyShown = context.AlreadyShown.ToHashSet();
        if (alreadyShown.Count > 0)
        {
            if (!context.PreviousDidNotAnswer)
            {
                return new AccessDecision.Deny(DenyReason.InvalidRequest);
            }

            if (alreadyShown.Count >= context.MaxContactsPerRequest)
            {
                return new AccessDecision.Deny(DenyReason.ContactLimitReached);
            }
        }

        var next = context.ValidatedRelations
            .Where(r => !alreadyShown.Contains(r.Id))
            .OrderBy(r => r.Priority)
            .ThenBy(r => r.Id)
            .FirstOrDefault();

        if (next is null)
        {
            return new AccessDecision.Deny(DenyReason.NoContact);
        }

        // 6 et 7. Le mode choisi par la relation décide : numéro montré ou demande relayée.
        return next.Mode switch
        {
            RelationMode.Direct => new AccessDecision.RevealOne(next.Id),
            RelationMode.Relay => new AccessDecision.Relay(next.Id),
            _ => throw new InvalidOperationException($"Mode de relation inconnu : {next.Mode}"),
        };
    }

    private static bool HasValidReason(AccessContext context) => context.Reason switch
    {
        null => false,
        // « Autre » n’a de sens qu’avec une explication.
        AccessReason.Other => !string.IsNullOrWhiteSpace(context.ReasonText),
        _ => true,
    };
}
