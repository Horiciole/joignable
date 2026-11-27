using Joignable.Application.Abstractions;
using Joignable.Application.Outbox;
using Joignable.Domain.Users;

namespace Joignable.Application.Users;

public interface IEmailVerificationRepository
{
    void Add(EmailVerification verification);

    Task<EmailVerification?> FindByTokenHashAsync(byte[] tokenHash, CancellationToken cancellationToken = default);

    /// <summary>Dernier lien non utilisé de l’utilisateur.</summary>
    Task<EmailVerification?> FindLatestPendingAsync(Guid userId, CancellationToken cancellationToken = default);
}

public enum EmailChangeResult { Unchanged, VerificationSent, Removed, Taken }

public enum EmailVerifyResult { Verified, Expired, Unknown, Taken }

/// <summary>Vérification de l’adresse e-mail par lien (JOI-015), envoyée par l’Outbox.</summary>
public sealed class EmailVerificationService(
    IEmailVerificationRepository verifications,
    IUserRepository users,
    UserContacts contacts,
    IFieldEncryptor encryptor,
    ILookupHasher lookupHasher,
    ISecretGenerator generator,
    ISecretHasher secretHasher,
    OutboxWriter outbox,
    IUnitOfWork unitOfWork,
    IClock clock)
{
    public const string Column = "EmailEnc";

    /// <summary>Ajoute le lien et l’e-mail à envoyer, sans enregistrer (unité de travail de l’appelant).</summary>
    public void Enqueue(Guid userId, string email)
    {
        var normalized = EmailNormalizer.Normalize(email);
        var now = clock.UtcNow;
        var id = Guid.CreateVersion7(now);
        var token = generator.NewToken(256);
        verifications.Add(EmailVerification.Create(
            id, userId, encryptor.Encrypt(normalized, id, Column), lookupHasher.Hash(normalized), secretHasher.Hash(token), now));
        outbox.EnqueueEmail(normalized, EmailVerificationTemplate.TemplateName, new Dictionary<string, string> { ["link"] = $"/email/verifier/{token}" });
    }

    /// <summary>
    /// Nouvelle adresse : si l’actuelle est vérifiée, elle reste en place jusqu’au clic ; sinon elle est remplacée
    /// tout de suite (non vérifiée). Adresse vide : retirée.
    /// </summary>
    public async Task<EmailChangeResult> ChangeEmailAsync(Guid userId, string? email, CancellationToken cancellationToken = default)
    {
        var user = await users.FindByIdAsync(userId, cancellationToken) ?? throw new InvalidOperationException("Utilisateur introuvable.");
        if (string.IsNullOrWhiteSpace(email))
        {
            if (user.EmailHash is null)
            {
                return EmailChangeResult.Unchanged;
            }

            contacts.SetEmail(user, null);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return EmailChangeResult.Removed;
        }

        var normalized = EmailNormalizer.Normalize(email);
        var hash = lookupHasher.Hash(normalized);
        if (user.EmailHash is not null && user.EmailHash.AsSpan().SequenceEqual(hash))
        {
            return EmailChangeResult.Unchanged;
        }

        if (await users.FindByEmailAsync(normalized, cancellationToken) is not null)
        {
            return EmailChangeResult.Taken;
        }

        if (user.EmailVerifiedAt is null)
        {
            contacts.SetEmail(user, normalized);
        }

        Enqueue(userId, normalized);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return EmailChangeResult.VerificationSent;
    }

    public async Task<bool> ResendAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await users.FindByIdAsync(userId, cancellationToken);
        var pending = await verifications.FindLatestPendingAsync(userId, cancellationToken);
        var email = pending is not null
            ? encryptor.Decrypt(pending.EmailEnc, pending.Id, Column)
            : user?.EmailVerifiedAt is null && user is not null ? contacts.ReadEmail(user) : null;
        if (email is null)
        {
            return false;
        }

        Enqueue(userId, email);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<EmailVerifyResult> VerifyAsync(string? token, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(token) || token.Length > 64)
        {
            return EmailVerifyResult.Unknown;
        }

        var verification = await verifications.FindByTokenHashAsync(secretHasher.Hash(token), cancellationToken);
        if (verification is null)
        {
            return EmailVerifyResult.Unknown;
        }

        var now = clock.UtcNow;
        if (!verification.TryUse(now))
        {
            return EmailVerifyResult.Expired;
        }

        var user = await users.FindByIdAsync(verification.UserId, cancellationToken);
        if (user is null)
        {
            return EmailVerifyResult.Unknown;
        }

        var email = encryptor.Decrypt(verification.EmailEnc, verification.Id, Column);
        var owner = await users.FindByEmailAsync(email, cancellationToken);
        if (owner is not null && owner.Id != user.Id)
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return EmailVerifyResult.Taken;
        }

        if (user.EmailHash is null || !user.EmailHash.AsSpan().SequenceEqual(verification.EmailHash))
        {
            contacts.SetEmail(user, email);
        }

        user.MarkEmailVerified(now);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return EmailVerifyResult.Verified;
    }
}

public sealed class EmailVerificationTemplate(string publicBaseUrl) : IEmailTemplate
{
    public const string TemplateName = "EmailVerification";

    public string Name => TemplateName;

    public RenderedEmail Render(IReadOnlyDictionary<string, string> data)
    {
        ArgumentNullException.ThrowIfNull(data);
        var link = data.GetValueOrDefault("link") is { } l && l.StartsWith('/') ? l : "/";
        return EmailLayout.Compose(
            "Joignable : vérifiez votre adresse e-mail",
            ["Confirmez votre adresse pour être prévenu de chaque accès à votre profil. Ce lien est valable 24 heures et ne sert qu’une fois.",
             "Si vous n’êtes pas à l’origine de cette demande, ignorez cet e-mail."],
            ("Vérifier mon adresse", publicBaseUrl.TrimEnd('/') + link));
    }
}
