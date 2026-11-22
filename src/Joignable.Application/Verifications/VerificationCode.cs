using System.Text;

namespace Joignable.Application.Verifications;

/// <summary>
/// Code de vérification envoyé par WhatsApp : 8 signes de l’alphabet sans ambiguïtés (spécifications §6).
/// </summary>
public static class VerificationCode
{
    public const int Length = 8;

    /// <summary>Forme affichée et pré-remplie dans le message : « ABCD-EFGH ».</summary>
    public static string Format(string code)
    {
        ArgumentNullException.ThrowIfNull(code);
        return code.Length == Length ? $"{code[..4]}-{code[4..]}" : code;
    }

    /// <summary>
    /// Codes possibles dans le texte d’un message : chaque groupe de lettres et de chiffres (tirets
    /// ignorés) de 8 signes, et chaque paire de groupes voisins qui en fait 8 (« ABCD EFGH »).
    /// Le texte est mis en majuscules : un code retapé à la main en minuscules est accepté.
    /// </summary>
    public static IReadOnlyList<string> ExtractCandidates(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return [];
        }

        var groups = new List<string>();
        var current = new StringBuilder();
        foreach (var c in text.ToUpperInvariant())
        {
            if (char.IsAsciiLetterOrDigit(c))
            {
                current.Append(c);
            }
            else if (c != '-' && current.Length > 0)
            {
                groups.Add(current.ToString());
                current.Clear();
            }
        }

        if (current.Length > 0)
        {
            groups.Add(current.ToString());
        }

        var candidates = new List<string>();
        for (var i = 0; i < groups.Count; i++)
        {
            if (groups[i].Length == Length)
            {
                candidates.Add(groups[i]);
            }
            else if (i + 1 < groups.Count && groups[i].Length + groups[i + 1].Length == Length)
            {
                candidates.Add(groups[i] + groups[i + 1]);
            }
        }

        return candidates.Distinct(StringComparer.Ordinal).Take(10).ToList();
    }
}
