namespace Joignable.Application.Users;

/// <summary>Forme canonique d’une adresse e-mail pour l’empreinte : espaces retirés, minuscules.</summary>
public static class EmailNormalizer
{
    public static string Normalize(string email)
    {
        ArgumentNullException.ThrowIfNull(email);
        return email.Trim().ToLowerInvariant();
    }
}
