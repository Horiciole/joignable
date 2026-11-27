using Joignable.Application.Abstractions;
using Joignable.Application.Identity;
using Microsoft.Extensions.Configuration;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Processing;

namespace Joignable.Infrastructure.Identity;

/// <summary>
/// Contrôle du type réel (signature JPEG ou PNG) puis réencodage en JPEG sans métadonnées (EXIF, position, appareil),
/// redimensionné à 2000 px au plus.
/// </summary>
public sealed class ImageSanitizer : IImageSanitizer
{
    private const int MaxSide = 2000;

    public byte[]? Sanitize(byte[] content)
    {
        ArgumentNullException.ThrowIfNull(content);
        var isJpeg = content.Length > 3 && content[0] == 0xFF && content[1] == 0xD8 && content[2] == 0xFF;
        var isPng = content.Length > 8 && content.AsSpan(0, 8).SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A });
        if (!isJpeg && !isPng)
        {
            return null;
        }

        try
        {
            using var image = Image.Load(content);
            image.Mutate(x => x.AutoOrient());
            if (image.Width > MaxSide || image.Height > MaxSide)
            {
                image.Mutate(x => x.Resize(new ResizeOptions { Size = new Size(MaxSide, MaxSide), Mode = ResizeMode.Max }));
            }

            image.Metadata.ExifProfile = null;
            image.Metadata.IptcProfile = null;
            image.Metadata.XmpProfile = null;
            image.Metadata.IccProfile = null;
            using var output = new MemoryStream();
            image.SaveAsJpeg(output, new JpegEncoder { Quality = 85 });
            return output.ToArray();
        }
        catch (Exception ex) when (ex is ImageFormatException or InvalidImageContentException or UnknownImageFormatException)
        {
            return null;
        }
    }
}

/// <summary>
/// Fichiers chiffrés (AES-256-GCM, chiffreur des champs, identifiant de la vérification et type en données authentifiées)
/// dans <c>Identity:StorageDirectory</c> (volume dédié). Le nom du fichier est aléatoire : rien en clair sur le disque.
/// </summary>
public sealed class EncryptedIdentityFileStore(IFieldEncryptor encryptor, IConfiguration configuration) : IIdentityFileStore
{
    private string Directory => configuration["Identity:StorageDirectory"] is { Length: > 0 } dir
        ? dir
        : Path.Combine(Path.GetTempPath(), "joignable-identity");

    public async Task<string> SaveAsync(byte[] content, Guid checkId, string kind, CancellationToken cancellationToken = default)
    {
        System.IO.Directory.CreateDirectory(Directory);
        var key = Convert.ToHexStringLower(System.Security.Cryptography.RandomNumberGenerator.GetBytes(16));
        var ciphertext = encryptor.Encrypt(Convert.ToBase64String(content), checkId, "IdentityFile:" + kind);
        await File.WriteAllBytesAsync(Path.Combine(Directory, key + ".bin"), ciphertext, cancellationToken);
        return key;
    }

    public async Task<byte[]?> ReadAsync(string key, Guid checkId, string kind, CancellationToken cancellationToken = default)
    {
        var path = PathFor(key);
        if (path is null || !File.Exists(path))
        {
            return null;
        }

        var ciphertext = await File.ReadAllBytesAsync(path, cancellationToken);
        return Convert.FromBase64String(encryptor.Decrypt(ciphertext, checkId, "IdentityFile:" + kind));
    }

    public Task DeleteAsync(string key, CancellationToken cancellationToken = default)
    {
        var path = PathFor(key);
        if (path is not null && File.Exists(path))
        {
            File.Delete(path);
        }

        return Task.CompletedTask;
    }

    private string? PathFor(string key) =>
        key.Length == 32 && key.All(Uri.IsHexDigit) ? Path.Combine(Directory, key + ".bin") : null;
}
