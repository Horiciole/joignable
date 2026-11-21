namespace Joignable.Web.Infrastructure;

/// <summary>Interrupteurs de configuration (spécifications §11).</summary>
public sealed class FeatureOptions
{
    public const string SectionName = "Features";

    /// <summary>Faux pendant le pilote : l’inscription exige un code d’invitation.</summary>
    public bool RegistrationOpen { get; set; }

    public bool SmsFallbackEnabled { get; set; }

    public bool RequesterSignupOpen { get; set; }

    /// <summary>Fige l’application en lecture seule en cas d’incident.</summary>
    public bool ReadOnlyMode { get; set; }
}

public sealed class ReverseProxyOptions
{
    public const string SectionName = "ReverseProxy";

    /// <summary>Réseaux (CIDR) d’où viennent les en-têtes de transfert de confiance : celui de Caddy.</summary>
    public string[] KnownNetworks { get; set; } = [];
}
