using Joignable.Application.Abstractions;
using Joignable.Application.Audit;
using Joignable.Application.Notifications;
using Joignable.Application.Users;
using Joignable.Application.Verifications;
using Joignable.Domain.Enums;
using Joignable.Domain.Identity;

namespace Joignable.Application.Identity;

/// <summary>Fichiers des pièces d’identité : chiffrés par l’application sur le volume dédié, jamais servis directement.</summary>
public interface IIdentityFileStore
{
    Task<string> SaveAsync(byte[] content, Guid checkId, string kind, CancellationToken cancellationToken = default);

    Task<byte[]?> ReadAsync(string key, Guid checkId, string kind, CancellationToken cancellationToken = default);

    Task DeleteAsync(string key, CancellationToken cancellationToken = default);
}

/// <summary>Contrôle du type réel et réencodage d’une image (retire les métadonnées : position, appareil…).</summary>
public interface IImageSanitizer
{
    /// <summary>Image JPEG réencodée, ou <c>null</c> si ce n’est ni un JPEG ni un PNG lisible.</summary>
    byte[]? Sanitize(byte[] content);
}

public interface IIdentityCheckRepository
{
    void Add(IdentityCheck check);

    Task<IdentityCheck?> FindAsync(Guid id, CancellationToken cancellationToken = default);

    Task<IdentityCheck?> FindLatestAsync(Guid userId, CancellationToken cancellationToken = default);

    Task<IdentityCheck?> FindApprovedAsync(Guid userId, CancellationToken cancellationToken = default);

    Task<List<IdentityCheck>> ListSubmittedAsync(int take, CancellationToken cancellationToken = default);

    Task<int> CountSubmittedAsync(CancellationToken cancellationToken = default);

    /// <summary>Vérifications dont les fichiers ont dépassé leur durée de conservation.</summary>
    Task<List<IdentityCheck>> ListFilesToPurgeAsync(DateTimeOffset now, CancellationToken cancellationToken = default);
}

public enum IdentitySubmitResult { Submitted, InvalidImage, TooLarge, AlreadyPending, AlreadyApproved }

/// <summary>Vérification d’identité des demandeurs (JOI-030) et décisions de la modération (JOI-031).</summary>
public sealed class IdentityService(
    IIdentityCheckRepository checks,
    IIdentityFileStore files,
    IImageSanitizer sanitizer,
    IUserRepository users,
    IAuditLog audit,
    NotificationService notifications,
    IUserSessionInvalidator sessions,
    IUnitOfWork unitOfWork,
    IClock clock)
{
    public const int MaxBytes = 5 * 1024 * 1024;
    public const string Document = "document";
    public const string Selfie = "selfie";

    public Task<IdentityCheck?> LatestAsync(Guid userId, CancellationToken cancellationToken = default) =>
        checks.FindLatestAsync(userId, cancellationToken);

    public async Task<bool> IsApprovedAsync(Guid userId, CancellationToken cancellationToken = default) =>
        await checks.FindApprovedAsync(userId, cancellationToken) is not null;

    public async Task<IdentitySubmitResult> SubmitAsync(
        Guid userId, string firstName, string lastName, byte[] document, byte[] selfie, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(selfie);
        var latest = await checks.FindLatestAsync(userId, cancellationToken);
        if (latest?.Status == IdentityCheckStatus.Submitted)
        {
            return IdentitySubmitResult.AlreadyPending;
        }

        if (latest?.Status == IdentityCheckStatus.Approved)
        {
            return IdentitySubmitResult.AlreadyApproved;
        }

        if (document.Length > MaxBytes || selfie.Length > MaxBytes)
        {
            return IdentitySubmitResult.TooLarge;
        }

        var cleanDocument = sanitizer.Sanitize(document);
        var cleanSelfie = sanitizer.Sanitize(selfie);
        if (cleanDocument is null || cleanSelfie is null)
        {
            return IdentitySubmitResult.InvalidImage;
        }

        var now = clock.UtcNow;
        var id = Guid.CreateVersion7(now);
        var documentKey = await files.SaveAsync(cleanDocument, id, Document, cancellationToken);
        var selfieKey = await files.SaveAsync(cleanSelfie, id, Selfie, cancellationToken);
        checks.Add(IdentityCheck.Submit(id, userId, firstName, lastName, documentKey, selfieKey, now));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await AlertAdminsAsync("Nouvelle pièce d’identité à vérifier.", "/admin/identites", cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return IdentitySubmitResult.Submitted;
    }

    public Task<List<IdentityCheck>> ListSubmittedAsync(CancellationToken cancellationToken = default) =>
        checks.ListSubmittedAsync(50, cancellationToken);

    public Task<IdentityCheck?> FindAsync(Guid checkId, CancellationToken cancellationToken = default) => checks.FindAsync(checkId, cancellationToken);

    /// <summary>Fichier déchiffré pour l’administration ; chaque consultation est journalisée d’abord.</summary>
    public async Task<byte[]?> ReadFileAsync(Guid adminId, Guid checkId, string kind, CancellationToken cancellationToken = default)
    {
        var check = await checks.FindAsync(checkId, cancellationToken);
        var key = kind == Document ? check?.DocumentBlobKey : check?.SelfieBlobKey;
        if (check is null || key is null)
        {
            return null;
        }

        await audit.AppendAdminAsync(new AdminAuditRecord(adminId, "IdentityFileViewed", "IdentityCheck", checkId.ToString(), kind), cancellationToken);
        return await files.ReadAsync(key, checkId, kind, cancellationToken);
    }

    public async Task<bool> ApproveAsync(Guid adminId, Guid checkId, CancellationToken cancellationToken = default)
    {
        var check = await checks.FindAsync(checkId, cancellationToken);
        var user = check is null ? null : await users.FindByIdAsync(check.UserId, cancellationToken);
        if (check is null || user is null || check.Status != IdentityCheckStatus.Submitted)
        {
            return false;
        }

        check.Approve(adminId, clock.UtcNow);
        user.AddRole(UserRole.Requester);
        await notifications.NotifyAsync(user.Id, NotificationKind.ReportUpdated, "Votre identité est vérifiée : vous pouvez faire une demande d’accès.", "/", cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await audit.AppendAdminAsync(new AdminAuditRecord(adminId, "IdentityApproved", "IdentityCheck", checkId.ToString(), null), cancellationToken);
        sessions.Invalidate(user.Id);
        return true;
    }

    public async Task<bool> RejectAsync(Guid adminId, Guid checkId, string reason, CancellationToken cancellationToken = default)
    {
        var check = await checks.FindAsync(checkId, cancellationToken);
        if (check is null || check.Status != IdentityCheckStatus.Submitted || string.IsNullOrWhiteSpace(reason))
        {
            return false;
        }

        check.Reject(adminId, reason, clock.UtcNow);
        await notifications.NotifyAsync(check.UserId, NotificationKind.ReportUpdated, $"Votre pièce d’identité a été refusée : {check.RejectReason} Vous pouvez en envoyer une nouvelle.", "/verification-identite", cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await audit.AppendAdminAsync(new AdminAuditRecord(adminId, "IdentityRejected", "IdentityCheck", checkId.ToString(), check.RejectReason), cancellationToken);
        return true;
    }

    private async Task AlertAdminsAsync(string message, string link, CancellationToken cancellationToken)
    {
        foreach (var admin in await users.ListByRoleAsync(UserRole.SuperAdmin, cancellationToken))
        {
            await notifications.NotifyAsync(admin.Id, NotificationKind.ReportUpdated, message, link, cancellationToken);
        }
    }
}

public enum RequesterSignupState { Pending, Succeeded, Refused, Restart }

/// <summary>
/// Compte de demandeur (JOI-030) : un numéro prouvé par WhatsApp (vérification <c>RequesterPhone</c>) ; un titulaire
/// existant garde son compte. Le rôle <c>Requester</c> vient avec l’identité approuvée.
/// </summary>
public sealed class RequesterSignupService(
    IUserRepository users, IVerificationRepository verifications, VerificationService verificationService,
    UserContacts contacts, ILookupHasher hasher, IUnitOfWork unitOfWork, IClock clock)
{
    public Task<StartedVerification?> StartAsync(string phoneE164, CancellationToken cancellationToken = default) =>
        verificationService.StartAsync(VerificationPurpose.RequesterPhone, null, phoneE164, cancellationToken);

    public async Task<(RequesterSignupState State, Domain.Users.User? User)> CompleteAsync(Guid verificationId, string phoneE164, CancellationToken cancellationToken = default)
    {
        var now = clock.UtcNow;
        var verification = await verifications.FindByIdAsync(verificationId, cancellationToken);
        if (verification is null || verification.Purpose != VerificationPurpose.RequesterPhone
            || !verification.ExpectedPhoneHash.AsSpan().SequenceEqual(hasher.Hash(phoneE164)))
        {
            return (RequesterSignupState.Restart, null);
        }

        if (verification.IsOpenAt(now))
        {
            return (RequesterSignupState.Pending, null);
        }

        if (!verification.TryConsume(now, LoginService.CompletionWindow))
        {
            return (RequesterSignupState.Restart, null);
        }

        var user = await users.FindByPhoneAsync(phoneE164, cancellationToken);
        if (user is null)
        {
            user = contacts.NewUser(phoneE164);
            user.MarkPhoneVerified(now);
            users.Add(user);
        }
        else if (user.Status != UserStatus.Active)
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return (RequesterSignupState.Refused, null);
        }

        user.RecordLogin(now);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return (RequesterSignupState.Succeeded, user);
    }
}
