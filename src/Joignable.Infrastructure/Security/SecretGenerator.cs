using System.Security.Cryptography;
using Joignable.Application.Abstractions;
using Microsoft.AspNetCore.WebUtilities;

namespace Joignable.Infrastructure.Security;

public sealed class SecretGenerator : ISecretGenerator
{
    /// <summary>32 signes : chiffres 2 à 9 et lettres sans I ni O (environ 5 bits par caractère).</summary>
    public const string CodeAlphabet = "23456789ABCDEFGHJKLMNPQRSTUVWXYZ";

    public string NewCode(int length)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(length, 4);
        return RandomNumberGenerator.GetString(CodeAlphabet, length);
    }

    public string NewToken(int bits)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(bits, 128);
        if (bits % 8 != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(bits), "Le nombre de bits doit être un multiple de 8.");
        }

        return WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(bits / 8));
    }

    public string NewNumericCode(int digits)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(digits, 4);
        return RandomNumberGenerator.GetString("0123456789", digits);
    }
}
