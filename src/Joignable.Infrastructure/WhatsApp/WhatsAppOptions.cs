namespace Joignable.Infrastructure.WhatsApp;

/// <summary>
/// Réglages de WhatsApp Business Platform (spécifications §6). <see cref="AppSecret"/> et
/// <see cref="VerifyToken"/> sont des secrets (<c>deploy/secrets/WhatsApp__AppSecret</c>…).
/// </summary>
public sealed class WhatsAppOptions
{
    public const string SectionName = "WhatsApp";

    /// <summary>Secret de l’application Meta : clé HMAC de l’en-tête <c>X-Hub-Signature-256</c>.</summary>
    public string AppSecret { get; set; } = "";

    /// <summary>Jeton choisi à l’inscription du webhook dans Meta, renvoyé dans <c>hub.verify_token</c>.</summary>
    public string VerifyToken { get; set; } = "";

    /// <summary>
    /// Identifiant Meta du numéro de l’application (<c>phone_number_id</c>). S’il est renseigné, les
    /// messages adressés à un autre numéro du même compte sont ignorés.
    /// </summary>
    public string PhoneNumberId { get; set; } = "";

    /// <summary>Numéro de l’application en E.164, pour le lien <c>wa.me</c> affiché aux utilisateurs.</summary>
    public string BusinessNumber { get; set; } = "";
}
