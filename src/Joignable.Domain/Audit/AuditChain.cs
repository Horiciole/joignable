using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Joignable.Domain.Audit;

/// <summary>
/// Chaîne d’empreintes des journaux : <c>RowHash = SHA-256(PrevHash || contenu canonique)</c>.
/// Le contenu canonique encode chaque champ avec sa longueur (−1 pour nul) : aucune ambiguïté
/// possible entre deux découpages des mêmes octets.
/// </summary>
public static class AuditChain
{
    private const byte FormatVersion = 1;

    /// <summary>Empreinte précédente de la toute première ligne.</summary>
    public static byte[] Genesis { get; } = new byte[32];

    /// <summary>PostgreSQL garde les dates à la microseconde : on tronque avant de hacher.</summary>
    public static DateTimeOffset Normalize(DateTimeOffset at)
    {
        var utc = at.ToUniversalTime();
        return new DateTimeOffset(utc.Ticks - (utc.Ticks % 10), TimeSpan.Zero);
    }

    public static byte[] ComputeRowHash(byte[] prevHash, IEnumerable<object?> fields)
    {
        ArgumentNullException.ThrowIfNull(prevHash);
        ArgumentNullException.ThrowIfNull(fields);

        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(prevHash);
        hash.AppendData([FormatVersion]);

        Span<byte> length = stackalloc byte[4];
        foreach (var field in fields)
        {
            var bytes = Encode(field);
            BinaryPrimitives.WriteInt32BigEndian(length, bytes?.Length ?? -1);
            hash.AppendData(length);
            if (bytes is not null)
            {
                hash.AppendData(bytes);
            }
        }

        return hash.GetHashAndReset();
    }

    private static byte[]? Encode(object? value) => value switch
    {
        null => null,
        byte[] b => b,
        string s => Encoding.UTF8.GetBytes(s),
        Guid g => Encoding.ASCII.GetBytes(g.ToString("D")),
        DateTimeOffset d => Encoding.ASCII.GetBytes(
            Normalize(d).ToString("yyyy-MM-dd'T'HH:mm:ss.ffffff'Z'", CultureInfo.InvariantCulture)),
        _ => throw new ArgumentException($"Type non prévu dans le contenu canonique : {value.GetType().Name}."),
    };
}
