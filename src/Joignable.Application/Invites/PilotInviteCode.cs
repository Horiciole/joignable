namespace Joignable.Application.Invites;

/// <summary>Format des codes d’invitation : 12 signes de l’alphabet sans ambiguïtés, lus par groupes de 4.</summary>
public static class PilotInviteCode
{
    public const int Length = 12;

    /// <summary>Majuscules, sans espaces ni tirets : « abcd-efgh jkmn » devient « ABCDEFGHJKMN ».</summary>
    public static string Normalize(string? input) =>
        string.Concat((input ?? string.Empty).Where(c => !char.IsWhiteSpace(c) && c != '-'))
            .ToUpperInvariant();

    /// <summary>Forme affichée : « ABCD-EFGH-JKMN ».</summary>
    public static string Format(string code)
    {
        ArgumentNullException.ThrowIfNull(code);
        return string.Join('-', code.Chunk(4).Select(c => new string(c)));
    }
}
