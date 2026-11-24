using Joignable.Application.Abstractions;
using Joignable.Application.Verifications;
using Joignable.Domain.Enums;
using Joignable.Domain.Users;

namespace Joignable.Application.Users;

public enum LoginState
{
    /// <summary>Message WhatsApp pas encore reçu.</summary>
    Pending,

    /// <summary>Numéro prouvé et compte actif : la session peut être ouverte.</summary>
    Succeeded,

    /// <summary>Numéro prouvé, mais aucun compte ne lui est associé.</summary>
    NoAccount,

    /// <summary>Compte suspendu ou banni.</summary>
    Refused,

    /// <summary>Vérification expirée, échouée, déjà utilisée ou inconnue : recommencer.</summary>
    Restart,
}

public sealed record LoginResult(LoginState State, User? User = null);

/// <summary>
/// Connexion sans mot de passe (spécifications §5 et §6) : on prouve à nouveau la possession du numéro
/// par un message WhatsApp (vérification <c>Login</c>).
/// </summary>
public sealed class LoginService(
    IUserRepository users,
    IVerificationRepository verifications,
    VerificationService verificationService,
    UserContacts contacts,
    ILookupHasher lookupHasher,
    ISuperAdminDirectory superAdmins,
    IUnitOfWork unitOfWork,
    IClock clock)
{
    /// <summary>Délai pour ouvrir la session après la réception du message.</summary>
    public static readonly TimeSpan CompletionWindow = TimeSpan.FromMinutes(10);

    /// <summary>
    /// Ouvre une vérification, que le numéro ait un compte ou non : la réponse est la même dans les deux
    /// cas (pas d’énumération). Renvoie <c>null</c> si le plafond horaire du numéro est atteint.
    /// </summary>
    public async Task<StartedVerification?> StartAsync(string phoneE164, CancellationToken cancellationToken = default)
    {
        var user = await users.FindByPhoneAsync(phoneE164, cancellationToken);
        if (user is null && superAdmins.IsDesignated(lookupHasher.Hash(phoneE164)))
        {
            // Super administrateur désigné sans compte (premier déploiement) : le compte est créé ici,
            // sans rôle ni numéro vérifié ; il ne s’ouvre qu’après la preuve WhatsApp.
            user = contacts.NewUser(phoneE164);
            users.Add(user);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return await verificationService.StartAsync(VerificationPurpose.Login, user?.Id, phoneE164, cancellationToken);
    }

    /// <summary>État de la vérification, pour l’interrogation de la page en attente.</summary>
    public async Task<VerificationStatus?> StatusAsync(Guid verificationId, CancellationToken cancellationToken = default)
    {
        var verification = await verifications.FindByIdAsync(verificationId, cancellationToken);
        if (verification is null || verification.Purpose != VerificationPurpose.Login)
        {
            return null;
        }

        verification.ExpireIfDue(clock.UtcNow);
        return verification.Status;
    }

    /// <summary>Utilise la vérification réussie (une seule fois) et renvoie le compte à connecter.</summary>
    public async Task<LoginResult> CompleteAsync(Guid verificationId, CancellationToken cancellationToken = default)
    {
        var now = clock.UtcNow;
        var verification = await verifications.FindByIdAsync(verificationId, cancellationToken);
        if (verification is null || verification.Purpose != VerificationPurpose.Login)
        {
            return new LoginResult(LoginState.Restart);
        }

        if (verification.IsOpenAt(now))
        {
            return new LoginResult(LoginState.Pending);
        }

        if (!verification.TryConsume(now, CompletionWindow))
        {
            return new LoginResult(LoginState.Restart);
        }

        var user = verification.SubjectId is { } id ? await users.FindByIdAsync(id, cancellationToken) : null;
        if (user is null)
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return new LoginResult(LoginState.NoAccount);
        }

        if (user.Status != UserStatus.Active)
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return new LoginResult(LoginState.Refused);
        }

        // La désignation suit la configuration à chaque connexion : un numéro retiré perd le rôle.
        if (superAdmins.IsDesignated(user.PhoneHash))
        {
            user.AddRole(UserRole.SuperAdmin);
            user.MarkPhoneVerified(now);
        }
        else
        {
            user.RemoveRole(UserRole.SuperAdmin);
        }

        user.RecordLogin(now);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new LoginResult(LoginState.Succeeded, user);
    }
}
