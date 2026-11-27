using System.Text.Json;
using Joignable.Domain.Enums;
using Microsoft.AspNetCore.DataProtection;

namespace Joignable.Web.Account;

/// <summary>
/// Vérification en cours dans ce navigateur : identifiant, usage, code à envoyer et, pour une inscription,
/// le formulaire saisi (chiffré avec le reste du cookie).
/// </summary>
public sealed record PendingVerification(
    Guid VerificationId, VerificationPurpose Purpose, string Code, DateTimeOffset ExpiresAt,
    Joignable.Application.Users.RegistrationDraft? Registration = null,
    string? PhoneE164 = null,
    bool Sms = false);

/// <summary>
/// Cookie chiffré et signé (protection des données) qui lie la vérification au navigateur qui l’a
/// demandée : seul ce navigateur peut ouvrir la session une fois le message reçu.
/// </summary>
public sealed class PendingVerificationCookie(IDataProtectionProvider protection, TimeProvider time)
{
    public const string Name = "__Host-joignable-verif";

    private readonly ITimeLimitedDataProtector _protector =
        protection.CreateProtector("Joignable.PendingVerification.v1").ToTimeLimitedDataProtector();

    public void Write(HttpResponse response, PendingVerification pending)
    {
        ArgumentNullException.ThrowIfNull(response);
        ArgumentNullException.ThrowIfNull(pending);

        var value = _protector.Protect(JsonSerializer.Serialize(pending), pending.ExpiresAt);
        response.Cookies.Append(Name, value, new CookieOptions
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.Lax,
            Path = "/",
            Expires = pending.ExpiresAt,
            IsEssential = true,
        });
    }

    public PendingVerification? Read(HttpRequest request, VerificationPurpose purpose)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!request.Cookies.TryGetValue(Name, out var value) || string.IsNullOrEmpty(value))
        {
            return null;
        }

        try
        {
            var pending = JsonSerializer.Deserialize<PendingVerification>(_protector.Unprotect(value, out _));
            return pending is not null && pending.Purpose == purpose && pending.ExpiresAt > time.GetUtcNow() ? pending : null;
        }
        catch (Exception ex) when (ex is System.Security.Cryptography.CryptographicException or JsonException)
        {
            return null;
        }
    }

    public static void Delete(HttpResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);
        response.Cookies.Delete(Name, new CookieOptions { Secure = true, Path = "/", SameSite = SameSiteMode.Lax });
    }
}
