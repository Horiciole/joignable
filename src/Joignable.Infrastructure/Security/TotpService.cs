using Joignable.Application.Abstractions;
using OtpNet;

namespace Joignable.Infrastructure.Security;

/// <summary>TOTP (RFC 6238) avec Otp.NET : SHA-1, 6 chiffres, 30 secondes, comme les applications courantes.</summary>
public sealed class TotpService : ITotp
{
    public const string Issuer = "Joignable";

    public string NewSecret() => Base32Encoding.ToString(KeyGeneration.GenerateRandomKey(20));

    public long? Match(string base32Secret, string? code, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrEmpty(base32Secret);
        var digits = string.Concat((code ?? string.Empty).Where(c => !char.IsWhiteSpace(c)));
        if (digits.Length != 6 || !digits.All(char.IsAsciiDigit))
        {
            return null;
        }

        var totp = new Totp(Base32Encoding.ToBytes(base32Secret));
        return totp.VerifyTotp(now.UtcDateTime, digits, out var step, new VerificationWindow(previous: 1, future: 1))
            ? step
            : null;
    }

    public string ProvisioningUri(string base32Secret, string accountLabel) =>
        new OtpUri(OtpType.Totp, base32Secret, accountLabel, Issuer).ToString();
}
