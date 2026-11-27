using Joignable.Application.Abstractions;
using Joignable.Application.Consents;
using Joignable.Application.Invites;
using Joignable.Application.Verifications;
using Joignable.Domain.Enums;
using Joignable.Domain.Profiles;
using Joignable.Domain.Users;

namespace Joignable.Application.Users;

public interface IProfileRepository
{
    void Add(Profile profile);

    Task<Profile?> FindByUserAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Profil non supprimé.</summary>
    Task<Profile?> FindAsync(Guid id, CancellationToken cancellationToken = default);

    Task<Profile?> FindByPublicTokenAsync(string token, CancellationToken cancellationToken = default);

    Task<Profile?> FindByShortCodeAsync(string shortCode, CancellationToken cancellationToken = default);
}

/// <summary>Formulaire d’inscription, gardé (chiffré) dans le navigateur le temps de la vérification WhatsApp.</summary>
public sealed record RegistrationDraft(
    string PhoneE164, string FirstName, string LastName, string City, string? Email, bool ShowFirstName,
    string? InviteCode, int TermsVersion, int PrivacyVersion);

public enum RegistrationState
{
    Pending,
    Succeeded,

    /// <summary>Le numéro (prouvé) a déjà un compte : rien n’est créé.</summary>
    AlreadyRegistered,

    InvalidInvite,

    /// <summary>Une nouvelle version des CGU ou de la confidentialité a été publiée pendant l’inscription.</summary>
    OutdatedTerms,

    EmailTaken,

    /// <summary>Vérification expirée, échouée, déjà utilisée ou pour un autre numéro.</summary>
    Restart,
}

public sealed record RegistrationResult(RegistrationState State, User? User = null);

/// <summary>
/// Inscription d’un titulaire (cahier des charges §4.1) : le compte n’est créé qu’après la preuve WhatsApp,
/// en une transaction avec le profil, les consentements et le code d’invitation.
/// </summary>
public sealed class RegistrationService(
    IUserRepository users,
    IProfileRepository profiles,
    IVerificationRepository verifications,
    VerificationService verificationService,
    PilotInviteService invites,
    ConsentService consents,
    UserContacts contacts,
    ISecretGenerator generator,
    ILookupHasher lookupHasher,
    EmailVerificationService emailVerification,
    IUnitOfWork unitOfWork,
    IClock clock)
{
    public Task<StartedVerification?> StartAsync(string phoneE164, CancellationToken cancellationToken = default) =>
        verificationService.StartAsync(VerificationPurpose.Register, null, phoneE164, cancellationToken);

    public async Task<RegistrationResult> CompleteAsync(
        Guid verificationId, RegistrationDraft draft, bool inviteRequired, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(draft);
        var now = clock.UtcNow;

        var verification = await verifications.FindByIdAsync(verificationId, cancellationToken);
        if (verification is null || verification.Purpose != VerificationPurpose.Register
            || !verification.ExpectedPhoneHash.AsSpan().SequenceEqual(lookupHasher.Hash(draft.PhoneE164)))
        {
            return new RegistrationResult(RegistrationState.Restart);
        }

        if (verification.IsOpenAt(now))
        {
            return new RegistrationResult(RegistrationState.Pending);
        }

        return await unitOfWork.InTransactionAsync<RegistrationResult>(async ct =>
        {
            if (!verification.TryConsume(now, LoginService.CompletionWindow))
            {
                return (new RegistrationResult(RegistrationState.Restart), false);
            }

            if (await users.FindByPhoneAsync(draft.PhoneE164, ct) is not null)
            {
                await unitOfWork.SaveChangesAsync(ct);
                return (new RegistrationResult(RegistrationState.AlreadyRegistered), true);
            }

            if (!string.IsNullOrWhiteSpace(draft.Email)
                && await users.FindByEmailAsync(EmailNormalizer.Normalize(draft.Email), ct) is not null)
            {
                return (new RegistrationResult(RegistrationState.EmailTaken), false);
            }

            var user = contacts.NewUser(draft.PhoneE164);
            user.MarkPhoneVerified(now);
            user.AddRole(UserRole.Holder);
            user.RecordLogin(now);
            contacts.SetEmail(user, draft.Email);
            users.Add(user);
            await unitOfWork.SaveChangesAsync(ct);

            if (inviteRequired && !await invites.TryConsumeAsync(draft.InviteCode, user.Id, ct))
            {
                return (new RegistrationResult(RegistrationState.InvalidInvite), false);
            }

            if (await consents.AcceptAsync(ConsentSubjectKind.Holder, user.Id, ConsentDocumentKind.Terms, draft.TermsVersion, ConsentProof.Web, ct) != ConsentOutcome.Recorded
                || await consents.AcceptAsync(ConsentSubjectKind.Holder, user.Id, ConsentDocumentKind.Privacy, draft.PrivacyVersion, ConsentProof.Web, ct) != ConsentOutcome.Recorded)
            {
                return (new RegistrationResult(RegistrationState.OutdatedTerms), false);
            }

            if (!string.IsNullOrWhiteSpace(draft.Email))
            {
                emailVerification.Enqueue(user.Id, draft.Email);
            }

            profiles.Add(Profile.Create(
                user.Id, draft.FirstName, draft.LastName, draft.City, draft.ShowFirstName,
                generator.NewToken(128), generator.NewCode(Profile.ShortCodeLength), now));
            await unitOfWork.SaveChangesAsync(ct);
            return (new RegistrationResult(RegistrationState.Succeeded, user), true);
        }, cancellationToken);
    }
}
