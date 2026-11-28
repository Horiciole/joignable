using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using Joignable.Application.Abstractions;
using Microsoft.Extensions.Options;

namespace Joignable.Infrastructure.Security;

/// <summary>
/// Section <c>Admin</c> : désignation du super administrateur au déploiement (spécifications §5).
/// Le numéro n’est jamais écrit dans la configuration, seulement son empreinte
/// (commande <c>admin empreinte &lt;numéro&gt;</c>).
/// </summary>
public sealed class AdminOptions : IValidatableObject
{
    public const string SectionName = "Admin";

    /// <summary>Empreintes base64 des numéros : le super administrateur et, au plus, un secours.</summary>
    public string[] SuperAdminPhoneHashes { get; set; } = [];

    /// <summary>
    /// Second facteur exigé pour l’administration. Faux seulement en développement (refusé au démarrage ailleurs) :
    /// la session du super administrateur reçoit alors d’office la revendication de second facteur.
    /// </summary>
    public bool RequireSecondFactor { get; set; } = true;

    /// <summary>Réseaux (CIDR) d’où l’administration est accessible ; vide : partout.</summary>
    public string[] AllowedNetworks { get; set; } = [];

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        var hashes = SuperAdminPhoneHashes.Where(h => !string.IsNullOrWhiteSpace(h)).ToArray();
        if (hashes.Length > 2)
        {
            yield return new ValidationResult("Admin:SuperAdminPhoneHashes : deux numéros au plus (titulaire et secours).");
        }

        foreach (var hash in hashes)
        {
            if (!TryDecode(hash, out _))
            {
                yield return new ValidationResult("Admin:SuperAdminPhoneHashes : empreinte invalide (base64 de 32 octets attendue).");
            }
        }

        foreach (var network in AllowedNetworks.Where(n => !string.IsNullOrWhiteSpace(n)))
        {
            if (!System.Net.IPNetwork.TryParse(network, out _))
            {
                yield return new ValidationResult($"Admin:AllowedNetworks : réseau invalide « {network} ».");
            }
        }
    }

    internal static bool TryDecode(string value, out byte[] bytes)
    {
        bytes = new byte[32];
        return Convert.TryFromBase64String(value.Trim(), bytes, out var written) && written == 32;
    }
}

public sealed class SuperAdminDirectory(IOptionsMonitor<AdminOptions> options) : ISuperAdminDirectory
{
    public bool IsDesignated(byte[] phoneHash)
    {
        ArgumentNullException.ThrowIfNull(phoneHash);
        foreach (var value in options.CurrentValue.SuperAdminPhoneHashes)
        {
            if (!string.IsNullOrWhiteSpace(value) && AdminOptions.TryDecode(value, out var expected)
                && CryptographicOperations.FixedTimeEquals(expected, phoneHash))
            {
                return true;
            }
        }

        return false;
    }
}
