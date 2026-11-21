namespace Joignable.Application.Abstractions;

/// <summary>
/// Chiffrement des champs sensibles (<c>*Enc</c>) : AES-256-GCM.
/// L’identifiant de ligne et le nom de colonne servent de données authentifiées,
/// ce qui empêche de copier un chiffré d’une ligne vers une autre.
/// </summary>
public interface IFieldEncryptor
{
    byte[] Encrypt(string plaintext, Guid rowId, string column);

    string Decrypt(byte[] ciphertext, Guid rowId, string column);

    /// <summary>Vrai si la valeur a été chiffrée avec une clé autre que la clé courante.</summary>
    bool NeedsReencryption(byte[] ciphertext);
}

/// <summary>Empreinte HMAC-SHA256 pour les recherches exactes (<c>*Hash</c>).</summary>
public interface ILookupHasher
{
    byte[] Hash(string normalizedValue);
}

/// <summary>Empreinte des codes et jetons (SHA-256 avec un poivre secret). Seule l’empreinte est stockée.</summary>
public interface ISecretHasher
{
    byte[] Hash(string secret);

    bool Verify(string secret, byte[] expectedHash);
}

/// <summary>Génération cryptographique de codes et de jetons.</summary>
public interface ISecretGenerator
{
    /// <summary>Code lisible sur un alphabet sans caractères ambigus (pas de 0, O, 1, I).</summary>
    string NewCode(int length);

    /// <summary>Jeton aléatoire encodé en base64url (128 bits → 22 caractères, 256 bits → 43).</summary>
    string NewToken(int bits);

    /// <summary>Code numérique pour le repli SMS.</summary>
    string NewNumericCode(int digits);
}
