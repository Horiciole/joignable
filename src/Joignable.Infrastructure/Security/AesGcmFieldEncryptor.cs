using System.Security.Cryptography;
using System.Text;
using Joignable.Application.Abstractions;
using Microsoft.Extensions.Options;

namespace Joignable.Infrastructure.Security;

/// <summary>
/// AES-256-GCM. Format : version (1 octet), longueur de l’identifiant de clé (1 octet),
/// identifiant de clé (ASCII), nonce (12 octets), étiquette (16 octets), texte chiffré.
/// Données authentifiées : en-tête + identifiant de ligne + nom de colonne.
/// </summary>
public sealed class AesGcmFieldEncryptor : IFieldEncryptor
{
    private const byte FormatVersion = 1;
    private const int NonceSize = 12;
    private const int TagSize = 16;

    private readonly string _currentKeyId;
    private readonly Dictionary<string, byte[]> _keys;

    public AesGcmFieldEncryptor(IOptions<CryptoOptions> options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var o = options.Value;

        _keys = o.EncryptionKeys.ToDictionary(
            kv => kv.Key,
            kv => KeyMaterial.Decode(kv.Value, $"Crypto:EncryptionKeys:{kv.Key}"),
            StringComparer.Ordinal);

        if (string.IsNullOrEmpty(o.CurrentKeyId) || !_keys.ContainsKey(o.CurrentKeyId))
        {
            throw new InvalidOperationException("Crypto:CurrentKeyId doit désigner une clé de Crypto:EncryptionKeys.");
        }

        if (o.CurrentKeyId.Length > byte.MaxValue || !o.CurrentKeyId.All(char.IsAscii))
        {
            throw new InvalidOperationException("Crypto:CurrentKeyId doit être un identifiant ASCII court.");
        }

        _currentKeyId = o.CurrentKeyId;
    }

    public byte[] Encrypt(string plaintext, Guid rowId, string column)
    {
        ArgumentNullException.ThrowIfNull(plaintext);
        ArgumentException.ThrowIfNullOrEmpty(column);

        var keyIdBytes = Encoding.ASCII.GetBytes(_currentKeyId);
        var headerLength = 2 + keyIdBytes.Length;
        var plainBytes = Encoding.UTF8.GetBytes(plaintext);

        var output = new byte[headerLength + NonceSize + TagSize + plainBytes.Length];
        output[0] = FormatVersion;
        output[1] = (byte)keyIdBytes.Length;
        keyIdBytes.CopyTo(output, 2);

        var nonce = output.AsSpan(headerLength, NonceSize);
        var tag = output.AsSpan(headerLength + NonceSize, TagSize);
        var cipher = output.AsSpan(headerLength + NonceSize + TagSize);
        RandomNumberGenerator.Fill(nonce);

        var aad = BuildAad(output.AsSpan(0, headerLength), rowId, column);
        using var aes = new AesGcm(_keys[_currentKeyId], TagSize);
        aes.Encrypt(nonce, plainBytes, cipher, tag, aad);

        CryptographicOperations.ZeroMemory(plainBytes);
        return output;
    }

    public string Decrypt(byte[] ciphertext, Guid rowId, string column)
    {
        ArgumentNullException.ThrowIfNull(ciphertext);
        ArgumentException.ThrowIfNullOrEmpty(column);

        var (keyId, headerLength) = ReadHeader(ciphertext);
        if (!_keys.TryGetValue(keyId, out var key))
        {
            throw new CryptographicException($"Clé de chiffrement inconnue : {keyId}.");
        }

        if (ciphertext.Length < headerLength + NonceSize + TagSize)
        {
            throw new CryptographicException("Valeur chiffrée tronquée.");
        }

        var span = ciphertext.AsSpan();
        var nonce = span.Slice(headerLength, NonceSize);
        var tag = span.Slice(headerLength + NonceSize, TagSize);
        var cipher = span[(headerLength + NonceSize + TagSize)..];
        var plain = new byte[cipher.Length];

        var aad = BuildAad(span[..headerLength], rowId, column);
        using var aes = new AesGcm(key, TagSize);
        aes.Decrypt(nonce, cipher, tag, plain, aad);

        try
        {
            return Encoding.UTF8.GetString(plain);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plain);
        }
    }

    public bool NeedsReencryption(byte[] ciphertext)
    {
        ArgumentNullException.ThrowIfNull(ciphertext);
        return ReadHeader(ciphertext).KeyId != _currentKeyId;
    }

    private static (string KeyId, int HeaderLength) ReadHeader(byte[] value)
    {
        if (value.Length < 2 || value[0] != FormatVersion)
        {
            throw new CryptographicException("Format de valeur chiffrée inconnu.");
        }

        var keyIdLength = value[1];
        if (value.Length < 2 + keyIdLength)
        {
            throw new CryptographicException("Valeur chiffrée tronquée.");
        }

        return (Encoding.ASCII.GetString(value, 2, keyIdLength), 2 + keyIdLength);
    }

    private static byte[] BuildAad(ReadOnlySpan<byte> header, Guid rowId, string column)
    {
        var columnBytes = Encoding.UTF8.GetBytes(column);
        var aad = new byte[header.Length + 16 + columnBytes.Length];
        header.CopyTo(aad);
        rowId.TryWriteBytes(aad.AsSpan(header.Length, 16));
        columnBytes.CopyTo(aad, header.Length + 16);
        return aad;
    }
}
