using System.Globalization;
using System.Text;

namespace Joignable.Domain.Profiles;

/// <summary>
/// Profil public d’un titulaire (spécifications §4) : nom, ville et deux points d’entrée publics, le jeton
/// du QR (128 bits) et le code court tapable. Créé à l’inscription (JOI-014), affiché par JOI-020.
/// </summary>
public sealed class Profile
{
    public const int NameMaxLength = 80;
    public const int ShortCodeLength = 8;

    private Profile()
    {
    }

    public Guid Id { get; private set; }

    public Guid UserId { get; private set; }

    public string FirstName { get; private set; } = string.Empty;

    public string LastName { get; private set; } = string.Empty;

    public string City { get; private set; } = string.Empty;

    /// <summary>Formes sans accents et en minuscules, pour la recherche par nom (JOI-032).</summary>
    public string FirstNameNormalized { get; private set; } = string.Empty;

    public string LastNameNormalized { get; private set; } = string.Empty;

    public string CityNormalized { get; private set; } = string.Empty;

    /// <summary>Jeton aléatoire du QR (base64url, 22 caractères) ; révocable (JOI-020).</summary>
    public string PublicToken { get; private set; } = string.Empty;

    /// <summary>Code court tapable, alphabet sans ambiguïtés ; affiché <c>JN-XXXX-XX</c>.</summary>
    public string ShortCode { get; private set; } = string.Empty;

    /// <summary>Afficher le prénom sur la page publique.</summary>
    public bool ShowFirstName { get; private set; }

    /// <summary>Autoriser l’accès direct des services d’urgence vérifiés (phase 2).</summary>
    public bool AllowEmergencyDirect { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    public static Profile Create(
        Guid userId, string firstName, string lastName, string city, bool showFirstName,
        string publicToken, string shortCode, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(publicToken);
        ArgumentException.ThrowIfNullOrWhiteSpace(shortCode);

        var profile = new Profile
        {
            Id = Guid.CreateVersion7(now),
            UserId = userId,
            PublicToken = publicToken,
            ShortCode = shortCode,
            ShowFirstName = showFirstName,
            CreatedAt = now,
        };
        profile.Rename(firstName, lastName, city);
        return profile;
    }

    public void Rename(string firstName, string lastName, string city)
    {
        FirstName = Clean(firstName, nameof(firstName));
        LastName = Clean(lastName, nameof(lastName));
        City = Clean(city, nameof(city));
        FirstNameNormalized = Normalize(FirstName);
        LastNameNormalized = Normalize(LastName);
        CityNormalized = Normalize(City);
    }

    /// <summary>Minuscules, sans accents ni espaces superflus : « Évélyne  Ngo » devient « evelyne ngo ».</summary>
    public static string Normalize(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        var decomposed = value.Trim().Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        var lastWasSpace = false;
        foreach (var c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            if (char.IsWhiteSpace(c))
            {
                if (!lastWasSpace)
                {
                    builder.Append(' ');
                }

                lastWasSpace = true;
                continue;
            }

            builder.Append(char.ToLowerInvariant(c));
            lastWasSpace = false;
        }

        return builder.ToString().Normalize(NormalizationForm.FormC);
    }

    private static string Clean(string value, string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, name);
        var trimmed = string.Join(' ', value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (trimmed.Length > NameMaxLength)
        {
            throw new ArgumentException($"{name} : {NameMaxLength} caractères au plus.", name);
        }

        return trimmed;
    }
}
