using Joignable.Application.Abstractions;
using Joignable.Application.Audit;
using Joignable.Domain.Users;

namespace Joignable.Application.Users;

public interface IRecoveryCodeRepository
{
    void Add(RecoveryCode code);

    Task<RecoveryCode?> FindUnusedAsync(Guid userId, byte[] codeHash, CancellationToken cancellationToken = default);

    Task<int> CountUnusedAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Supprime tous les codes d’un utilisateur (nouvel enrôlement).</summary>
    Task DeleteAllAsync(Guid userId, CancellationToken cancellationToken = default);
}

public enum SecondFactorOutcome { Accepted, AcceptedWithRecoveryCode, Rejected, NotEnrolled }

/// <summary>
/// Second facteur du super administrateur (spécifications §5) : enrôlement TOTP obligatoire, codes de
/// secours à usage unique, chaque geste écrit dans <c>AdminAuditLog</c>.
/// </summary>
public sealed class SecondFactorService(
    IUserRepository users,
    IRecoveryCodeRepository recoveryCodes,
    UserContacts contacts,
    ITotp totp,
    ISecretGenerator generator,
    ISecretHasher hasher,
    IAuditLog audit,
    IUnitOfWork unitOfWork,
    IUserSessionInvalidator sessions,
    IClock clock)
{
    public const int RecoveryCodeCount = 10;
    public const int RecoveryCodeLength = 10;

    public string NewSecret() => totp.NewSecret();

    public string ProvisioningUri(string secret) => totp.ProvisioningUri(secret, "Super administrateur");

    /// <summary>
    /// Enregistre le secret si le code saisi correspond, et renvoie les codes de secours en clair (affichés
    /// une seule fois). <c>null</c> si le code est faux. Change l’empreinte de sécurité : les autres
    /// sessions de l’utilisateur tombent.
    /// </summary>
    public async Task<IReadOnlyList<string>?> EnrollAsync(Guid userId, string secret, string? code, CancellationToken cancellationToken = default)
    {
        var user = await users.FindByIdAsync(userId, cancellationToken) ?? throw new InvalidOperationException("Utilisateur introuvable.");
        var now = clock.UtcNow;
        if (totp.Match(secret, code, now) is not { } step)
        {
            return null;
        }

        contacts.SetTotpSecret(user, secret);
        user.TryUseTotpStep(step);
        await recoveryCodes.DeleteAllAsync(userId, cancellationToken);

        var plain = new List<string>(RecoveryCodeCount);
        for (var i = 0; i < RecoveryCodeCount; i++)
        {
            var value = generator.NewCode(RecoveryCodeLength);
            recoveryCodes.Add(RecoveryCode.Create(userId, hasher.Hash(value), now));
            plain.Add($"{value[..5]}-{value[5..]}");
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await audit.AppendAdminAsync(new AdminAuditRecord(userId, "SecondFactorEnrolled", "User", userId.ToString(), null), cancellationToken);
        sessions.Invalidate(userId);
        return plain;
    }

    /// <summary>Vérifie un code TOTP (non rejoué) ou, à défaut, un code de secours inutilisé.</summary>
    public async Task<SecondFactorOutcome> VerifyAsync(Guid userId, string? code, CancellationToken cancellationToken = default)
    {
        var user = await users.FindByIdAsync(userId, cancellationToken) ?? throw new InvalidOperationException("Utilisateur introuvable.");
        var secret = contacts.ReadTotpSecret(user);
        if (secret is null)
        {
            return SecondFactorOutcome.NotEnrolled;
        }

        var now = clock.UtcNow;
        if (totp.Match(secret, code, now) is { } step)
        {
            if (!user.TryUseTotpStep(step))
            {
                return SecondFactorOutcome.Rejected;
            }

            await unitOfWork.SaveChangesAsync(cancellationToken);
            await audit.AppendAdminAsync(new AdminAuditRecord(userId, "SecondFactorVerified", "User", userId.ToString(), null), cancellationToken);
            return SecondFactorOutcome.Accepted;
        }

        var normalized = NormalizeRecoveryCode(code);
        if (normalized.Length == RecoveryCodeLength
            && await recoveryCodes.FindUnusedAsync(userId, hasher.Hash(normalized), cancellationToken) is { } recovery
            && recovery.TryUse(now))
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
            var left = await recoveryCodes.CountUnusedAsync(userId, cancellationToken);
            await audit.AppendAdminAsync(
                new AdminAuditRecord(userId, "RecoveryCodeUsed", "User", userId.ToString(), $"{left} code(s) de secours restant(s)"),
                cancellationToken);
            return SecondFactorOutcome.AcceptedWithRecoveryCode;
        }

        return SecondFactorOutcome.Rejected;
    }

    /// <summary>Trop d’échecs : journalisé, puis la session est coupée par l’appelant.</summary>
    public Task RecordLockoutAsync(Guid userId, CancellationToken cancellationToken = default) =>
        audit.AppendAdminAsync(new AdminAuditRecord(userId, "SecondFactorLocked", "User", userId.ToString(), null), cancellationToken);

    public static string NormalizeRecoveryCode(string? input) =>
        string.Concat((input ?? string.Empty).Where(char.IsAsciiLetterOrDigit)).ToUpperInvariant();
}
