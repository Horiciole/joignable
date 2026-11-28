using System.Security.Claims;
using Joignable.Application.Users;
using Joignable.Web.Account;
using Joignable.Web.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Caching.Memory;
using QRCoder;

namespace Joignable.Web.Pages.Account;

/// <summary>
/// Second facteur du super administrateur (spécifications §5) : enrôlement à la première connexion, puis
/// code à chaque session. Cinq codes faux en 15 minutes coupent la session.
/// </summary>
[Authorize(Policy = Policies.RequireSuperAdminRole)]
[EnableRateLimiting(RateLimits.Admin)]
public sealed class SecondFactorModel(
    SecondFactorService secondFactor,
    IUserRepository users,
    SessionSignIn sessions,
    IDataProtectionProvider protection,
    IMemoryCache cache,
    TimeProvider time,
    Microsoft.Extensions.Options.IOptionsMonitor<Joignable.Infrastructure.Security.AdminOptions> admin) : PageModel
{
    public const int MaxFailures = 5;
    private static readonly TimeSpan EnrollmentLifetime = TimeSpan.FromMinutes(15);

    public enum View { Enroll, Verify, RecoveryCodes }

    [BindProperty(SupportsGet = true, Name = "retour")]
    public string? ReturnUrl { get; set; }

    [BindProperty]
    public string? Code { get; set; }

    /// <summary>Secret en cours d’enrôlement, chiffré et limité dans le temps (jamais en clair dans la page).</summary>
    [BindProperty]
    public string? PendingSecret { get; set; }

    [BindProperty(SupportsGet = true, Name = "recent")]
    public bool AskedForRecent { get; set; }

    public View Mode { get; private set; }

    public string? SecretForDisplay { get; private set; }

    public string? QrDataUri { get; private set; }

    public IReadOnlyList<string> RecoveryCodes { get; private set; } = [];

    public string? Error { get; private set; }

    private Guid UserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    private ITimeLimitedDataProtector Protector =>
        protection.CreateProtector("Joignable.SecondFactor.Enrollment.v1").ToTimeLimitedDataProtector();

    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        if (!admin.CurrentValue.RequireSecondFactor)
        {
            // Développement : une session ouverte avant de désactiver le second facteur n’a pas la preuve attendue
            // par la politique d’administration ; on la renouvelle au lieu de boucler.
            if (User.FindFirst(JoignableClaims.SecondFactor) is null)
            {
                await ReissueSessionAsync(cancellationToken);
            }

            return LocalRedirect(SafeReturn());
        }

        var user = await users.FindByIdAsync(UserId, cancellationToken);
        if (user?.TotpSecretEnc is null)
        {
            ShowEnrollment(secondFactor.NewSecret());
        }
        else
        {
            Mode = View.Verify;
        }

        return Page();
    }

    public async Task<IActionResult> OnPostEnrollAsync(CancellationToken cancellationToken)
    {
        string secret;
        try
        {
            secret = Protector.Unprotect(PendingSecret ?? string.Empty);
        }
        catch (System.Security.Cryptography.CryptographicException)
        {
            return RedirectToPage(new { retour = ReturnUrl });
        }

        var codes = await secondFactor.EnrollAsync(UserId, secret, Code, cancellationToken);
        if (codes is null)
        {
            if (await CountFailureAsync(cancellationToken) is { } lockedOut)
            {
                return lockedOut;
            }

            ShowEnrollment(secret);
            Error = "Ce code ne correspond pas. Vérifiez l’heure du téléphone et saisissez le code affiché maintenant.";
            return Page();
        }

        await ReissueSessionAsync(cancellationToken);
        Mode = View.RecoveryCodes;
        RecoveryCodes = codes;
        return Page();
    }

    public async Task<IActionResult> OnPostVerifyAsync(CancellationToken cancellationToken)
    {
        var outcome = await secondFactor.VerifyAsync(UserId, Code, cancellationToken);
        switch (outcome)
        {
            case SecondFactorOutcome.Accepted:
            case SecondFactorOutcome.AcceptedWithRecoveryCode:
                cache.Remove(FailureKey);
                await ReissueSessionAsync(cancellationToken);
                return LocalRedirect(SafeReturn());

            case SecondFactorOutcome.NotEnrolled:
                return RedirectToPage(new { retour = ReturnUrl });

            default:
                if (await CountFailureAsync(cancellationToken) is { } lockedOut)
                {
                    return lockedOut;
                }

                Mode = View.Verify;
                Error = "Code refusé. Saisissez le code affiché maintenant par l’application, ou un code de secours inutilisé.";
                return Page();
        }
    }

    public string SafeReturn() => LoginModel.SafeReturnUrl(ReturnUrl) is "/" ? "/admin" : LoginModel.SafeReturnUrl(ReturnUrl);

    private string FailureKey => $"mfa-fail:{UserId:N}";

    /// <summary>Compte un échec ; au cinquième, journalise, coupe la session et renvoie vers la connexion.</summary>
    private async Task<IActionResult?> CountFailureAsync(CancellationToken cancellationToken)
    {
        var failures = cache.GetOrCreate(FailureKey, e =>
        {
            e.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(15);
            return new int[1];
        })!;
        if (Interlocked.Increment(ref failures[0]) < MaxFailures)
        {
            return null;
        }

        cache.Remove(FailureKey);
        await secondFactor.RecordLockoutAsync(UserId, cancellationToken);
        await SessionSignIn.SignOutAsync(HttpContext);
        return LocalRedirect("/connexion");
    }

    private async Task ReissueSessionAsync(CancellationToken cancellationToken)
    {
        var user = await users.FindByIdAsync(UserId, cancellationToken) ?? throw new InvalidOperationException("Utilisateur introuvable.");
        var expires = await SessionInfo.CurrentExpiresUtcAsync(HttpContext);
        await sessions.SignInAsync(HttpContext, user, secondFactorAt: time.GetUtcNow(), keepExpiresUtc: expires);
    }

    private void ShowEnrollment(string secret)
    {
        Mode = View.Enroll;
        PendingSecret = Protector.Protect(secret, EnrollmentLifetime);
        SecretForDisplay = string.Join(' ', secret.Chunk(4).Select(c => new string(c)));
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(secondFactor.ProvisioningUri(secret), QRCodeGenerator.ECCLevel.M);
        var svg = new SvgQRCode(data).GetGraphic(4);
        QrDataUri = "data:image/svg+xml;base64," + Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(svg));
    }
}
