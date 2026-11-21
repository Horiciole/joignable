using Joignable.Application.Abstractions;
using PhoneNumbers;

namespace Joignable.Infrastructure.Contacts;

public sealed class PhoneNormalizer : IPhoneNormalizer
{
    /// <summary>Région utilisée quand le numéro est saisi sans indicatif.</summary>
    public const string DefaultRegion = "CM";

    private static readonly PhoneNumberUtil Util = PhoneNumberUtil.GetInstance();

    public bool TryNormalize(string? input, out string e164)
    {
        e164 = "";
        if (string.IsNullOrWhiteSpace(input) || input.Length > 32)
        {
            return false;
        }

        try
        {
            var number = Util.Parse(input, DefaultRegion);
            if (!Util.IsValidNumber(number))
            {
                return false;
            }

            e164 = Util.Format(number, PhoneNumberFormat.E164);
            return true;
        }
        catch (NumberParseException)
        {
            return false;
        }
    }
}
