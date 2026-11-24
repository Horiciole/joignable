using Joignable.Application.Abstractions;
using Joignable.Domain.Users;

namespace Joignable.Application.Users;

/// <summary>
/// Seul endroit qui chiffre et déchiffre les coordonnées d’un <see cref="User"/>.
/// L’identifiant de ligne et le nom de colonne entrent dans les données authentifiées.
/// </summary>
public sealed class UserContacts(IFieldEncryptor encryptor, ILookupHasher hasher, IClock clock)
{
    /// <remarks><c>phoneE164</c> : numéro déjà normalisé par <c>IPhoneNormalizer</c>.</remarks>
    public User NewUser(string phoneE164)
    {
        ArgumentException.ThrowIfNullOrEmpty(phoneE164);

        var now = clock.UtcNow;
        var id = Guid.CreateVersion7(now);
        return User.Create(
            id,
            encryptor.Encrypt(phoneE164, id, nameof(User.PhoneEnc)),
            hasher.Hash(phoneE164),
            now);
    }

    public void SetEmail(User user, string? email)
    {
        ArgumentNullException.ThrowIfNull(user);

        if (string.IsNullOrWhiteSpace(email))
        {
            user.SetEmail(null, null);
            return;
        }

        var normalized = EmailNormalizer.Normalize(email);
        user.SetEmail(
            encryptor.Encrypt(normalized, user.Id, nameof(User.EmailEnc)),
            hasher.Hash(normalized));
    }

    public string ReadPhone(User user)
    {
        ArgumentNullException.ThrowIfNull(user);
        return encryptor.Decrypt(user.PhoneEnc, user.Id, nameof(User.PhoneEnc));
    }

    public string? ReadEmail(User user)
    {
        ArgumentNullException.ThrowIfNull(user);
        return user.EmailEnc is null ? null : encryptor.Decrypt(user.EmailEnc, user.Id, nameof(User.EmailEnc));
    }

    /// <summary>Le secret TOTP est chiffré comme les coordonnées (spécifications §8).</summary>
    public void SetTotpSecret(User user, string? base32Secret)
    {
        ArgumentNullException.ThrowIfNull(user);
        user.SetTotpSecret(base32Secret is null
            ? null
            : encryptor.Encrypt(base32Secret, user.Id, nameof(User.TotpSecretEnc)));
    }

    public string? ReadTotpSecret(User user)
    {
        ArgumentNullException.ThrowIfNull(user);
        return user.TotpSecretEnc is null
            ? null
            : encryptor.Decrypt(user.TotpSecretEnc, user.Id, nameof(User.TotpSecretEnc));
    }

    /// <summary>
    /// Rechiffre avec la clé courante les coordonnées et le secret TOTP chiffrés avec une ancienne clé.
    /// Renvoie vrai si quelque chose a changé.
    /// </summary>
    public bool Reencrypt(User user)
    {
        ArgumentNullException.ThrowIfNull(user);
        var stale = encryptor.NeedsReencryption(user.PhoneEnc)
            || (user.EmailEnc is not null && encryptor.NeedsReencryption(user.EmailEnc))
            || (user.TotpSecretEnc is not null && encryptor.NeedsReencryption(user.TotpSecretEnc));
        if (!stale)
        {
            return false;
        }

        var email = ReadEmail(user);
        var totp = ReadTotpSecret(user);
        user.ReplaceCiphertexts(
            encryptor.Encrypt(ReadPhone(user), user.Id, nameof(User.PhoneEnc)),
            email is null ? null : encryptor.Encrypt(email, user.Id, nameof(User.EmailEnc)),
            totp is null ? null : encryptor.Encrypt(totp, user.Id, nameof(User.TotpSecretEnc)));
        return true;
    }
}
