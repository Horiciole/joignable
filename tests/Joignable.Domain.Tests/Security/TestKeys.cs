using System.Security.Cryptography;
using Joignable.Infrastructure.Security;
using Microsoft.Extensions.Options;

namespace Joignable.Domain.Tests.Security;

internal static class TestKeys
{
    public static string NewKey() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    public static IOptions<CryptoOptions> Options(string currentKeyId = "k1", Dictionary<string, string>? keys = null) =>
        Microsoft.Extensions.Options.Options.Create(new CryptoOptions
        {
            CurrentKeyId = currentKeyId,
            EncryptionKeys = keys ?? new() { ["k1"] = NewKey() },
            LookupKey = NewKey(),
            Pepper = NewKey(),
        });
}
