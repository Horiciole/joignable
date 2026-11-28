using Joignable.Application.Abstractions;
using Joignable.Domain.Enums;
using Joignable.Domain.Verifications;

namespace Joignable.Application.Verifications;

/// <summary>Vérification ouverte et son code en clair, à afficher une seule fois.</summary>
public sealed record StartedVerification(Verification Verification, string Code);

/// <summary>Réglages des vérifications (section <c>Verification</c>) : valeurs de départ, à calibrer.</summary>
public sealed class VerificationSettings
{
    public const string SectionName = "Verification";

    /// <summary>Vérifications par numéro et par heure (spécifications §6 : environ 5).</summary>
    public int MaxPerPhonePerHour { get; set; } = VerificationService.MaxPerPhonePerHour;
}

/// <summary>Création des vérifications par WhatsApp (spécifications §6, étape 1).</summary>
public sealed class VerificationService(
    IVerificationRepository verifications,
    IUnitOfWork unitOfWork,
    ISecretGenerator generator,
    ISecretHasher secretHasher,
    ILookupHasher lookupHasher,
    VerificationSettings settings,
    IClock clock)
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(30);

    /// <summary>Plafond par défaut, par numéro et par heure (spécifications §6, « Limites et cas d’erreur »).</summary>
    public const int MaxPerPhonePerHour = 5;

    /// <summary>État d’une vérification de cet usage, pour l’interrogation de la page en attente.</summary>
    public async Task<VerificationStatus?> StatusAsync(Guid id, VerificationPurpose purpose, CancellationToken cancellationToken = default)
    {
        var verification = await verifications.FindByIdAsync(id, cancellationToken);
        if (verification is null || verification.Purpose != purpose)
        {
            return null;
        }

        verification.ExpireIfDue(clock.UtcNow);
        return verification.Status;
    }

    /// <summary>
    /// Ouvre une vérification pour un numéro déjà normalisé. Renvoie <c>null</c> si le plafond horaire
    /// du numéro est atteint.
    /// </summary>
    public async Task<StartedVerification?> StartAsync(
        VerificationPurpose purpose, Guid? subjectId, string phoneE164, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(phoneE164);

        var now = clock.UtcNow;
        var recent = await verifications.CountCreatedForPhoneSinceAsync(phoneE164, now.AddHours(-1), cancellationToken);
        if (recent >= settings.MaxPerPhonePerHour)
        {
            return null;
        }

        var code = generator.NewCode(VerificationCode.Length);
        var verification = Verification.Create(
            purpose, subjectId, lookupHasher.Hash(phoneE164), secretHasher.Hash(code),
            VerificationChannel.WhatsApp, now, Lifetime);
        verifications.Add(verification);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new StartedVerification(verification, code);
    }
}
