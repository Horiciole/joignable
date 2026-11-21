using System.Text;
using Joignable.Application.Abstractions;
using PhoneNumbers;

namespace Joignable.Infrastructure.Contacts;

/// <summary>Masquage pour la modération : on garde l’indicatif, le premier chiffre et les deux derniers.</summary>
public sealed class ContactMasker : IContactMasker
{
    private const char Dot = '•';
    private static readonly PhoneNumberUtil Util = PhoneNumberUtil.GetInstance();

    public string MaskPhone(string e164)
    {
        ArgumentException.ThrowIfNullOrEmpty(e164);

        string countryCode;
        string national;
        try
        {
            var number = Util.Parse(e164, null);
            countryCode = number.CountryCode.ToString(System.Globalization.CultureInfo.InvariantCulture);
            national = Util.GetNationalSignificantNumber(number);
        }
        catch (NumberParseException)
        {
            return new string(Dot, 6);
        }

        var masked = new StringBuilder(national.Length + 4);
        for (var i = 0; i < national.Length; i++)
        {
            if (i > 0 && i % 3 == 0)
            {
                masked.Append(' ');
            }

            var keep = i == 0 || i >= national.Length - 2;
            masked.Append(keep ? national[i] : Dot);
        }

        return $"+{countryCode} {masked}";
    }

    public string MaskEmail(string email)
    {
        ArgumentException.ThrowIfNullOrEmpty(email);

        var at = email.LastIndexOf('@');
        if (at <= 0 || at == email.Length - 1)
        {
            return new string(Dot, 6);
        }

        var local = email[..at];
        var domain = email[(at + 1)..];
        var lastDot = domain.LastIndexOf('.');
        var tld = lastDot > 0 ? domain[lastDot..] : "";

        return $"{local[0]}{Dot}{Dot}{Dot}@{domain[0]}{Dot}{Dot}{Dot}{tld}";
    }
}
