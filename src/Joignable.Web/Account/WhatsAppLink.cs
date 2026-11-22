using Joignable.Application.Verifications;
using Joignable.Infrastructure.WhatsApp;
using Microsoft.Extensions.Options;

namespace Joignable.Web.Account;

/// <summary>Lien <c>wa.me</c> qui ouvre WhatsApp avec le message pré-rempli contenant le code (spécifications §6).</summary>
public sealed class WhatsAppLink(IOptionsSnapshot<WhatsAppOptions> options)
{
    public static string Message(string code) => $"Joignable : mon code est {VerificationCode.Format(code)}";

    /// <summary>Lien, ou <c>null</c> si le numéro de l’application n’est pas configuré.</summary>
    public string? For(string code)
    {
        var digits = new string(options.Value.BusinessNumber.Where(char.IsAsciiDigit).ToArray());
        return digits.Length == 0 ? null : $"https://wa.me/{digits}?text={Uri.EscapeDataString(Message(code))}";
    }
}
