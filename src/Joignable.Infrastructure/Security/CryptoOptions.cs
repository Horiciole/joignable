namespace Joignable.Infrastructure.Security;

/// <summary>
/// Clés fournies par des secrets Docker ou des variables d’environnement,
/// jamais dans le dépôt ni dans la base (spécifications §8).
/// Toutes les clés sont encodées en base64 et font 32 octets.
/// </summary>
public sealed class CryptoOptions
{
    public const string SectionName = "Crypto";

    /// <summary>Identifiant de la clé utilisée pour chiffrer les nouvelles valeurs.</summary>
    public string CurrentKeyId { get; set; } = "";

    /// <summary>Clés de chiffrement par identifiant ; les anciennes restent pour la lecture.</summary>
    public Dictionary<string, string> EncryptionKeys { get; set; } = [];

    /// <summary>Clé HMAC des empreintes de recherche, distincte des clés de chiffrement.</summary>
    public string LookupKey { get; set; } = "";

    /// <summary>Poivre secret des empreintes de codes et de jetons.</summary>
    public string Pepper { get; set; } = "";
}
