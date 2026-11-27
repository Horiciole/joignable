using Joignable.Application.Verifications;
using Joignable.Web.Infrastructure;
using Microsoft.Extensions.Options;

namespace Joignable.Web.Account;

/// <summary>Repli SMS commun aux pages d’attente (JOI-018) : bascule la vérification en cours vers un code par SMS.</summary>
public sealed class SmsFallback(SmsFallbackService service, PendingVerificationCookie cookie, IOptionsSnapshot<FeatureOptions> features)
{
    public bool Enabled => features.Value.SmsFallbackEnabled;

    /// <summary>Envoie le SMS ; renvoie le message à afficher et le nouvel état du cookie.</summary>
    public async Task<(string Message, PendingVerification Pending)> StartAsync(HttpResponse response, PendingVerification pending, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pending);
        if (pending.PhoneE164 is null)
        {
            return ("Le code par SMS n’est pas disponible ici. Utilisez WhatsApp.", pending);
        }

        var start = await service.StartAsync(pending.VerificationId, pending.PhoneE164, Enabled, cancellationToken);
        switch (start.Result)
        {
            case SmsStartResult.Sent:
                var next = pending with { VerificationId = start.Verification!.Id, Code = string.Empty, ExpiresAt = start.Verification.ExpiresAt, Sms = true };
                cookie.Write(response, next);
                return ("Un code à 6 chiffres vient de partir par SMS. Il est valable 10 minutes.", next);
            case SmsStartResult.DailyLimit:
                return ("Un SMS a déjà été envoyé à ce numéro aujourd’hui. Réessayez demain, ou utilisez WhatsApp.", pending);
            case SmsStartResult.MonthlyCap:
                return ("L’envoi de SMS est momentanément indisponible. Utilisez WhatsApp, ou réessayez plus tard.", pending);
            default:
                return ("Le code par SMS n’est pas disponible pour le moment. Utilisez WhatsApp.", pending);
        }
    }

    public Task<SmsCodeResult> VerifyAsync(PendingVerification pending, string? code, CancellationToken cancellationToken) =>
        service.VerifyCodeAsync(pending.VerificationId, code, cancellationToken);
}
