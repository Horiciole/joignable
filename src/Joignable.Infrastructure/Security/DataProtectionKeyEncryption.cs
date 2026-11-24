using System.Xml.Linq;
using Joignable.Application.Abstractions;
using Microsoft.AspNetCore.DataProtection.XmlEncryption;
using Microsoft.Extensions.DependencyInjection;

namespace Joignable.Infrastructure.Security;

/// <summary>
/// Chiffrement au repos des clés ASP.NET Data Protection (gardées en base) avec le chiffreur des champs
/// (AES-256-GCM, clés de <c>Crypto:EncryptionKeys</c>) : une copie de la base ne suffit pas à forger des
/// cookies de session ni à lire les cookies protégés.
/// </summary>
public sealed class FieldXmlEncryptor(IFieldEncryptor encryptor) : IXmlEncryptor
{
    internal const string Column = "DataProtectionKey";
    internal const string ElementName = "joignableEncryptedKey";

    public EncryptedXmlInfo Encrypt(XElement plaintextElement)
    {
        ArgumentNullException.ThrowIfNull(plaintextElement);
        var ciphertext = encryptor.Encrypt(plaintextElement.ToString(SaveOptions.DisableFormatting), Guid.Empty, Column);
        return new EncryptedXmlInfo(
            new XElement(ElementName, new XAttribute("version", 1), Convert.ToBase64String(ciphertext)),
            typeof(FieldXmlDecryptor));
    }
}

/// <summary>Instancié par Data Protection avec le fournisseur de services (constructeur obligatoire).</summary>
public sealed class FieldXmlDecryptor(IServiceProvider services) : IXmlDecryptor
{
    public XElement Decrypt(XElement encryptedElement)
    {
        ArgumentNullException.ThrowIfNull(encryptedElement);
        var encryptor = services.GetRequiredService<IFieldEncryptor>();
        return XElement.Parse(encryptor.Decrypt(Convert.FromBase64String(encryptedElement.Value), Guid.Empty, FieldXmlEncryptor.Column));
    }
}
