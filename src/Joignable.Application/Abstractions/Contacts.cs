namespace Joignable.Application.Abstractions;

/// <summary>Normalisation des numéros en E.164 (libphonenumber), région par défaut : Cameroun.</summary>
public interface IPhoneNormalizer
{
    /// <summary>Renvoie le numéro en E.164, ou <c>false</c> s’il n’est pas valide.</summary>
    bool TryNormalize(string? input, out string e164);
}

/// <summary>Seul service autorisé à produire une version masquée d’une coordonnée pour l’affichage.</summary>
public interface IContactMasker
{
    /// <summary>Exemple : <c>+237 6•• ••• •12</c>.</summary>
    string MaskPhone(string e164);

    /// <summary>Exemple : <c>m•••@g•••.com</c>.</summary>
    string MaskEmail(string email);
}
