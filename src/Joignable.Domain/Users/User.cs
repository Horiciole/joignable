using Joignable.Domain.Enums;

namespace Joignable.Domain.Users;

/// <summary>
/// Compte d’une personne (titulaire, demandeur, administrateur). Aucun mot de passe :
/// la connexion repose sur la possession du numéro (spécifications §5 et §6).
/// Les coordonnées n’existent ici que chiffrées (<c>*Enc</c>) et en empreinte (<c>*Hash</c>) ;
/// le chiffrement est fait par la couche Application, avec <see cref="Id"/> comme donnée authentifiée.
/// </summary>
public sealed class User
{
    private readonly List<UserRoleAssignment> _roles = [];

    private User()
    {
    }

    public Guid Id { get; private set; }

    public byte[] PhoneEnc { get; private set; } = [];

    public byte[] PhoneHash { get; private set; } = [];

    public byte[]? EmailEnc { get; private set; }

    public byte[]? EmailHash { get; private set; }

    public DateTimeOffset? PhoneVerifiedAt { get; private set; }

    public DateTimeOffset? EmailVerifiedAt { get; private set; }

    public UserStatus Status { get; private set; }

    public byte[]? TotpSecretEnc { get; private set; }

    /// <summary>Dernier pas de temps TOTP accepté : un code déjà utilisé ne sert pas une seconde fois.</summary>
    public long? TotpLastStep { get; private set; }

    /// <summary>Change à chaque événement qui doit couper toutes les sessions (spécifications §5).</summary>
    public string SecurityStamp { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? LastLoginAt { get; private set; }

    public IReadOnlyCollection<UserRoleAssignment> Roles => _roles;

    /// <summary>Nouveau compte actif. L’identifiant est choisi avant le chiffrement : il entre dans les données authentifiées.</summary>
    public static User Create(Guid id, byte[] phoneEnc, byte[] phoneHash, DateTimeOffset now)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("L’identifiant est obligatoire.", nameof(id));
        }

        ArgumentNullException.ThrowIfNull(phoneEnc);
        ArgumentNullException.ThrowIfNull(phoneHash);

        return new User
        {
            Id = id,
            PhoneEnc = phoneEnc,
            PhoneHash = phoneHash,
            Status = UserStatus.Active,
            SecurityStamp = NewStamp(),
            CreatedAt = now,
        };
    }

    public bool HasRole(UserRole role) => _roles.Exists(r => r.Role == role);

    public void AddRole(UserRole role)
    {
        if (!HasRole(role))
        {
            _roles.Add(new UserRoleAssignment(Id, role));
        }
    }

    public void RemoveRole(UserRole role) => _roles.RemoveAll(r => r.Role == role);

    public void MarkPhoneVerified(DateTimeOffset now) => PhoneVerifiedAt ??= now;

    /// <summary>Remplace l’e-mail ; il redevient non vérifié.</summary>
    public void SetEmail(byte[]? emailEnc, byte[]? emailHash)
    {
        if ((emailEnc is null) != (emailHash is null))
        {
            throw new ArgumentException("Le chiffré et l’empreinte de l’e-mail vont ensemble.");
        }

        EmailEnc = emailEnc;
        EmailHash = emailHash;
        EmailVerifiedAt = null;
    }

    public void MarkEmailVerified(DateTimeOffset now)
    {
        if (EmailHash is null)
        {
            throw new InvalidOperationException("Aucun e-mail à vérifier.");
        }

        EmailVerifiedAt ??= now;
    }

    public void SetTotpSecret(byte[]? totpSecretEnc)
    {
        TotpSecretEnc = totpSecretEnc;
        TotpLastStep = null;
        RotateSecurityStamp();
    }

    public void RecordLogin(DateTimeOffset now) => LastLoginAt = now;

    /// <summary>Accepte un code TOTP de ce pas de temps s’il est postérieur au dernier utilisé (pas de rejeu).</summary>
    public bool TryUseTotpStep(long step)
    {
        if (TotpLastStep is { } last && step <= last)
        {
            return false;
        }

        TotpLastStep = step;
        return true;
    }

    /// <summary>Suspension ou bannissement : les sessions ouvertes tombent à la requête suivante.</summary>
    public void ChangeStatus(UserStatus status)
    {
        if (Status == status)
        {
            return;
        }

        Status = status;
        RotateSecurityStamp();
    }

    /// <summary>
    /// Réécriture des valeurs chiffrées avec la clé courante (rotation, spécifications §8). Les valeurs en
    /// clair sont les mêmes : l’empreinte de sécurité ne change pas.
    /// </summary>
    public void ReplaceCiphertexts(byte[] phoneEnc, byte[]? emailEnc, byte[]? totpSecretEnc)
    {
        ArgumentNullException.ThrowIfNull(phoneEnc);
        PhoneEnc = phoneEnc;
        EmailEnc = emailEnc;
        TotpSecretEnc = totpSecretEnc;
    }

    public void RotateSecurityStamp() => SecurityStamp = NewStamp();

    private static string NewStamp() => Guid.NewGuid().ToString("N");
}
