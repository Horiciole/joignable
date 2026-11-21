namespace Joignable.Infrastructure.Security;

internal static class KeyMaterial
{
    public const int KeySize = 32;

    public static byte[] Decode(string base64, string name)
    {
        if (string.IsNullOrWhiteSpace(base64))
        {
            throw new InvalidOperationException($"La clé « {name} » n’est pas configurée.");
        }

        byte[] key;
        try
        {
            key = Convert.FromBase64String(base64);
        }
        catch (FormatException ex)
        {
            throw new InvalidOperationException($"La clé « {name} » n’est pas du base64 valide.", ex);
        }

        if (key.Length != KeySize)
        {
            throw new InvalidOperationException($"La clé « {name} » doit faire {KeySize} octets.");
        }

        return key;
    }
}
