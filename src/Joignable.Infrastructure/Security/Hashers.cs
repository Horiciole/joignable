using System.Security.Cryptography;
using System.Text;
using Joignable.Application.Abstractions;
using Microsoft.Extensions.Options;

namespace Joignable.Infrastructure.Security;

/// <summary>HMAC-SHA256 avec une clé distincte de celle du chiffrement.</summary>
public sealed class HmacLookupHasher(IOptions<CryptoOptions> options) : ILookupHasher
{
    private readonly byte[] _key = KeyMaterial.Decode(options.Value.LookupKey, "Crypto:LookupKey");

    public byte[] Hash(string normalizedValue)
    {
        ArgumentNullException.ThrowIfNull(normalizedValue);
        return HMACSHA256.HashData(_key, Encoding.UTF8.GetBytes(normalizedValue));
    }
}

/// <summary>SHA-256 avec un poivre secret, pour les codes de vérification et les jetons.</summary>
public sealed class PepperedSecretHasher(IOptions<CryptoOptions> options) : ISecretHasher
{
    private readonly byte[] _pepper = KeyMaterial.Decode(options.Value.Pepper, "Crypto:Pepper");

    public byte[] Hash(string secret)
    {
        ArgumentNullException.ThrowIfNull(secret);
        // HMAC plutôt qu’une simple concaténation : même coût, pas d’ambiguïté de construction.
        return HMACSHA256.HashData(_pepper, Encoding.UTF8.GetBytes(secret));
    }

    public bool Verify(string secret, byte[] expectedHash)
    {
        ArgumentNullException.ThrowIfNull(expectedHash);
        return CryptographicOperations.FixedTimeEquals(Hash(secret), expectedHash);
    }
}
