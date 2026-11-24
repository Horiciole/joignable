namespace Joignable.Web.Infrastructure;

/// <summary>Noms des politiques d’autorisation (spécifications §5).</summary>
public static class Policies
{
    public const string RequireHolder = nameof(RequireHolder);
    public const string RequireVerifiedRequester = nameof(RequireVerifiedRequester);
    public const string RequireSuperAdmin = nameof(RequireSuperAdmin);

    /// <summary>Rôle seul, sans second facteur : pages d’enrôlement et de saisie du code.</summary>
    public const string RequireSuperAdminRole = nameof(RequireSuperAdminRole);
}

/// <summary>Noms des revendications propres à Joignable.</summary>
public static class JoignableClaims
{
    /// <summary>Présente quand la pièce d’identité du demandeur est approuvée.</summary>
    public const string IdentityVerified = "joignable:identity_verified";

    /// <summary>Présente quand le second facteur a été validé pendant la session ; valeur : heure Unix de la validation.</summary>
    public const string SecondFactor = "joignable:mfa";

    /// <summary>Copie de <c>SecurityStamp</c>, comparée à la base pour couper les sessions.</summary>
    public const string SecurityStamp = "joignable:stamp";
}

/// <summary>Noms des limites de débit (spécifications §10).</summary>
public static class RateLimits
{
    public const string PublicToken = nameof(PublicToken);
    public const string Admin = nameof(Admin);
    public const string WhatsAppWebhook = nameof(WhatsAppWebhook);
    public const string VerificationStart = nameof(VerificationStart);
}
