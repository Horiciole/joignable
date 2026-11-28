using System.Security.Claims;
using System.Text;
using Joignable.Domain.Enums;
using QRCoder;

namespace Joignable.Web.Infrastructure;

/// <summary>Adresses publiques (QR, code, invitation), bâties sur <c>App:PublicBaseUrl</c>.</summary>
public sealed class PublicUrls(IConfiguration configuration)
{
    public string Base => (configuration["App:PublicBaseUrl"] is { Length: > 0 } url ? url : "https://joignable.net").TrimEnd('/');

    public string Profile(string publicToken) => $"{Base}/p/{publicToken}";

    public string Code(string shortCode) => $"{Base}/c/{shortCode}";

    public string Invitation(string inviteToken) => $"{Base}/i/{inviteToken}";

    /// <summary>Nom de domaine affiché (« joignable.net »).</summary>
    public string Host => new Uri(Base).Host;
}

public static class QrCodes
{
    /// <summary>QR code SVG avec sa zone blanche (4 modules), correction d’erreur moyenne : lisible imprimé petit.</summary>
    public static string Svg(string content, int pixelsPerModule = 6)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(content, QRCodeGenerator.ECCLevel.M);
        return new SvgQRCode(data).GetGraphic(pixelsPerModule, "#12262b", "#ffffff", drawQuietZones: true);
    }

    /// <summary>Image <c>data:</c> (autorisée par la CSP, contrairement à un SVG en ligne avec styles).</summary>
    public static string DataUri(string content) =>
        "data:image/svg+xml;base64," + Convert.ToBase64String(Encoding.UTF8.GetBytes(Svg(content)));
}

public static class ClaimsExtensions
{
    public static Guid Id(this ClaimsPrincipal user)
    {
        ArgumentNullException.ThrowIfNull(user);
        return Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);
    }
}

public static class Labels
{
    public static string Kind(RelationKind kind) => kind switch
    {
        RelationKind.Parent => "Parent",
        RelationKind.Spouse => "Conjoint",
        RelationKind.Sibling => "Frère ou sœur",
        RelationKind.Child => "Enfant",
        RelationKind.Friend => "Ami",
        _ => "Autre",
    };

    /// <summary>Numéro lisible : « +237 6 52 61 21 77 » pour le Cameroun, tel quel ailleurs.</summary>
    public static string Phone(string e164)
    {
        ArgumentNullException.ThrowIfNull(e164);
        return e164.Length == 13 && e164.StartsWith("+237", StringComparison.Ordinal)
            ? $"+237 {e164[4]} {e164[5..7]} {e164[7..9]} {e164[9..11]} {e164[11..13]}"
            : e164;
    }

    public static string Mode(RelationMode mode) => mode == RelationMode.Relay ? "Par l’application" : "Accès direct";

    public static string Reason(AccessReason reason) => reason switch
    {
        AccessReason.Unreachable => "Personne injoignable",
        AccessReason.Medical => "Urgence médicale",
        AccessReason.Accident => "Accident",
        _ => "Autre",
    };
}
