using System.Security.Cryptography;
using Joignable.Infrastructure.Security;

namespace Joignable.Domain.Tests.Security;

public sealed class AesGcmFieldEncryptorTests
{
    private static readonly Guid Row = Guid.NewGuid();

    [Fact]
    public void AllerRetour_RestitueLaValeur()
    {
        var encryptor = new AesGcmFieldEncryptor(TestKeys.Options());

        var cipher = encryptor.Encrypt("+237690000012", Row, "PhoneEnc");

        Assert.Equal("+237690000012", encryptor.Decrypt(cipher, Row, "PhoneEnc"));
    }

    [Fact]
    public void DeuxChiffrements_SontDifferents()
    {
        var encryptor = new AesGcmFieldEncryptor(TestKeys.Options());

        Assert.NotEqual(encryptor.Encrypt("x", Row, "PhoneEnc"), encryptor.Encrypt("x", Row, "PhoneEnc"));
    }

    [Fact]
    public void Modification_EstDetectee()
    {
        var encryptor = new AesGcmFieldEncryptor(TestKeys.Options());
        var cipher = encryptor.Encrypt("+237690000012", Row, "PhoneEnc");

        cipher[^1] ^= 0x01;

        Assert.ThrowsAny<CryptographicException>(() => encryptor.Decrypt(cipher, Row, "PhoneEnc"));
    }

    [Fact]
    public void AutreLigne_EstRefusee()
    {
        var encryptor = new AesGcmFieldEncryptor(TestKeys.Options());
        var cipher = encryptor.Encrypt("+237690000012", Row, "PhoneEnc");

        Assert.ThrowsAny<CryptographicException>(() => encryptor.Decrypt(cipher, Guid.NewGuid(), "PhoneEnc"));
    }

    [Fact]
    public void AutreColonne_EstRefusee()
    {
        var encryptor = new AesGcmFieldEncryptor(TestKeys.Options());
        var cipher = encryptor.Encrypt("+237690000012", Row, "PhoneEnc");

        Assert.ThrowsAny<CryptographicException>(() => encryptor.Decrypt(cipher, Row, "EmailEnc"));
    }

    [Fact]
    public void Rotation_LesAnciennesValeursRestentLisibles()
    {
        var oldKey = TestKeys.NewKey();
        var before = new AesGcmFieldEncryptor(TestKeys.Options("k1", new() { ["k1"] = oldKey }));
        var cipher = before.Encrypt("secret", Row, "EmailEnc");

        var after = new AesGcmFieldEncryptor(TestKeys.Options("k2", new() { ["k1"] = oldKey, ["k2"] = TestKeys.NewKey() }));

        Assert.Equal("secret", after.Decrypt(cipher, Row, "EmailEnc"));
        Assert.True(after.NeedsReencryption(cipher));
        Assert.False(after.NeedsReencryption(after.Encrypt("secret", Row, "EmailEnc")));
    }

    [Fact]
    public void CleCouranteAbsente_EchoueAuDemarrage()
    {
        Assert.Throws<InvalidOperationException>(() => new AesGcmFieldEncryptor(TestKeys.Options("absente")));
    }

    [Fact]
    public void CleDeMauvaiseTaille_EchoueAuDemarrage()
    {
        var options = TestKeys.Options("k1", new() { ["k1"] = Convert.ToBase64String(new byte[16]) });

        Assert.Throws<InvalidOperationException>(() => new AesGcmFieldEncryptor(options));
    }
}
