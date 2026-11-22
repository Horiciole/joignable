using System.ComponentModel.DataAnnotations;
using System.Net;

namespace Joignable.Infrastructure.Messaging;

public enum SmtpSecurity
{
    /// <summary>TLS dès la connexion (port 465).</summary>
    SslOnConnect,

    /// <summary>Connexion en clair puis STARTTLS obligatoire (port 587).</summary>
    StartTls,

    /// <summary>Sans chiffrement : accepté uniquement vers la boucle locale (Mailpit en développement).</summary>
    None,
}

/// <summary>
/// Boîte d’envoi SMTP (JOI-005, boîte LWS pour le pilote). Sans <see cref="Host"/>, aucun e-mail
/// n’est envoyé (<c>NullEmailSender</c>). Le mot de passe est un secret (<c>deploy/secrets/smtp_password</c>).
/// </summary>
public sealed class SmtpOptions : IValidatableObject
{
    public const string SectionName = "Smtp";

    public string Host { get; set; } = "";

    [Range(1, 65535)]
    public int Port { get; set; } = 465;

    public SmtpSecurity Security { get; set; } = SmtpSecurity.SslOnConnect;

    /// <summary>Identifiant de la boîte ; vide si le serveur n’exige pas d’authentification (Mailpit).</summary>
    public string Username { get; set; } = "";

    public string Password { get; set; } = "";

    /// <summary>Adresse d’expédition, par exemple <c>ne-pas-repondre@joignable.net</c>.</summary>
    public string FromAddress { get; set; } = "";

    public string FromName { get; set; } = "Joignable";

    [Range(1, 120)]
    public int TimeoutSeconds { get; set; } = 30;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(Host);

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!IsConfigured)
        {
            yield break;
        }

        if (string.IsNullOrWhiteSpace(FromAddress) || !FromAddress.Contains('@', StringComparison.Ordinal))
        {
            yield return new ValidationResult("Smtp:FromAddress est obligatoire quand Smtp:Host est renseigné.", [nameof(FromAddress)]);
        }

        if (Security == SmtpSecurity.None && !IsLoopback(Host))
        {
            yield return new ValidationResult(
                "Smtp:Security=None n’est permis que vers la boucle locale : TLS obligatoire ailleurs.", [nameof(Security)]);
        }

        if (!string.IsNullOrEmpty(Username) && string.IsNullOrEmpty(Password))
        {
            yield return new ValidationResult("Smtp:Password manque (secret smtp_password).", [nameof(Password)]);
        }
    }

    internal static bool IsLoopback(string host) =>
        string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase)
        || (IPAddress.TryParse(host, out var ip) && IPAddress.IsLoopback(ip));
}
