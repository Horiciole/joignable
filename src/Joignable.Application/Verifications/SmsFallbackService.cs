using Joignable.Application.Abstractions;
using Joignable.Application.Notifications;
using Joignable.Application.Users;
using Joignable.Domain.Enums;
using Joignable.Domain.Verifications;

namespace Joignable.Application.Verifications;

/// <summary>Réglages du repli SMS (section <c>Sms</c>).</summary>
public sealed class SmsSettings
{
    public const string SectionName = "Sms";

    /// <summary>
    /// <c>None</c> (rien n’est envoyé), <c>Simulated</c> (développement : boîte <c>/dev/sms</c>) ou un fournisseur réel :
    /// <c>Twilio</c>, <c>Vonage</c>, <c>Infobip</c> (identifiants : <c>SmsProviderOptions</c> dans l’infrastructure).
    /// </summary>
    public string Provider { get; set; } = "None";

    /// <summary>Plafond mensuel global de SMS (coût) ; alerte au super administrateur à 80 %.</summary>
    public int MonthlyCap { get; set; } = 200;
}

public enum SmsStartResult { Sent, Disabled, DailyLimit, MonthlyCap, NotAllowed, SendFailed }

public sealed record SmsStart(SmsStartResult Result, Verification? Verification = null);

public enum SmsCodeResult { Verified, Wrong, Ended }

/// <summary>
/// Repli SMS de la vérification (JOI-018) : code à 6 chiffres valable 10 minutes, gardé en empreinte ; un SMS par
/// numéro et par jour ; plafond mensuel global, alerte au super administrateur à 80 %. Une vérification SMS a les
/// mêmes effets qu’un message WhatsApp.
/// </summary>
public sealed class SmsFallbackService(
    IVerificationRepository verifications,
    ISmsSender sms,
    ISecretGenerator generator,
    ISecretHasher secretHasher,
    ILookupHasher lookupHasher,
    IEnumerable<IVerificationEffect> effects,
    IUserRepository users,
    NotificationService notifications,
    SmsSettings settings,
    IUnitOfWork unitOfWork,
    IClock clock)
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);
    public const int CodeDigits = 6;

    /// <summary>
    /// Remplace la vérification WhatsApp en cours par une vérification SMS envoyée à <paramref name="phoneE164"/>
    /// (le numéro doit être celui attendu).
    /// </summary>
    public async Task<SmsStart> StartAsync(Guid currentVerificationId, string phoneE164, bool enabled, CancellationToken cancellationToken = default)
    {
        if (!enabled || settings.Provider == "None")
        {
            return new SmsStart(SmsStartResult.Disabled);
        }

        var now = clock.UtcNow;
        var current = await verifications.FindByIdAsync(currentVerificationId, cancellationToken);
        var phoneHash = lookupHasher.Hash(phoneE164);
        if (current is null || !current.IsOpenAt(now) || !current.ExpectedPhoneHash.AsSpan().SequenceEqual(phoneHash))
        {
            return new SmsStart(SmsStartResult.NotAllowed);
        }

        if (await verifications.CountSmsSinceAsync(phoneHash, now.AddDays(-1), cancellationToken) >= 1)
        {
            return new SmsStart(SmsStartResult.DailyLimit);
        }

        var monthStart = new DateTimeOffset(now.Year, now.Month, 1, 0, 0, 0, TimeSpan.Zero);
        var sentThisMonth = await verifications.CountSmsSinceAsync(null, monthStart, cancellationToken);
        if (sentThisMonth >= settings.MonthlyCap)
        {
            await AlertAdminsAsync($"Plafond mensuel de SMS atteint ({settings.MonthlyCap}) : le repli SMS est bloqué jusqu’au mois prochain.", cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return new SmsStart(SmsStartResult.MonthlyCap);
        }

        var code = generator.NewNumericCode(CodeDigits);
        var verification = Verification.Create(current.Purpose, current.SubjectId, phoneHash, secretHasher.Hash(code), VerificationChannel.Sms, now, Lifetime);
        try
        {
            await sms.SendAsync(phoneE164, $"Joignable : votre code est {code}. Il expire dans 10 minutes. Ne le donnez à personne.", cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return new SmsStart(SmsStartResult.SendFailed);
        }

        verifications.Add(verification);
        if (sentThisMonth + 1 == (int)Math.Ceiling(settings.MonthlyCap * 0.8))
        {
            await AlertAdminsAsync($"80 % du plafond mensuel de SMS atteint ({sentThisMonth + 1} sur {settings.MonthlyCap}).", cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new SmsStart(SmsStartResult.Sent, verification);
    }

    /// <summary>Code saisi dans la page : succès (effets de l’usage appliqués), essai compté, ou vérification terminée.</summary>
    public async Task<SmsCodeResult> VerifyCodeAsync(Guid smsVerificationId, string? code, CancellationToken cancellationToken = default)
    {
        var now = clock.UtcNow;
        var verification = await verifications.FindByIdAsync(smsVerificationId, cancellationToken);
        if (verification is null || verification.Channel != VerificationChannel.Sms || !verification.IsOpenAt(now))
        {
            return SmsCodeResult.Ended;
        }

        var digits = string.Concat((code ?? string.Empty).Where(char.IsAsciiDigit));
        if (digits.Length != CodeDigits || !secretHasher.Verify(digits, verification.CodeHash))
        {
            verification.RegisterFailedAttempt(now);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return verification.IsOpenAt(now) ? SmsCodeResult.Wrong : SmsCodeResult.Ended;
        }

        verification.TryVerify(null, now);
        foreach (var effect in effects.Where(e => e.Purpose == verification.Purpose))
        {
            await effect.ApplyAsync(verification, cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return SmsCodeResult.Verified;
    }

    private async Task AlertAdminsAsync(string message, CancellationToken cancellationToken)
    {
        foreach (var admin in await users.ListByRoleAsync(UserRole.SuperAdmin, cancellationToken))
        {
            await notifications.NotifyAsync(admin.Id, NotificationKind.ReportUpdated, message, "/admin", cancellationToken);
        }
    }
}
