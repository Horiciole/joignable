using Joignable.Domain.Enums;
using Joignable.Domain.Verifications;

namespace Joignable.Application.Verifications;

/// <summary>
/// Effet métier d’une vérification réussie, propre à un usage (spécifications §6, tableau des usages) :
/// inscription (JOI-014), connexion (JOI-016), consentement d’un proche (JOI-024), numéro d’un
/// demandeur (JOI-030). Appelé dans la même unité de travail que le passage à <c>Verified</c>.
/// </summary>
public interface IVerificationEffect
{
    VerificationPurpose Purpose { get; }

    Task ApplyAsync(Verification verification, CancellationToken cancellationToken);
}
