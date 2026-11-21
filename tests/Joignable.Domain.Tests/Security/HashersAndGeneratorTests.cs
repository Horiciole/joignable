using Joignable.Infrastructure.Security;

namespace Joignable.Domain.Tests.Security;

public sealed class HashersAndGeneratorTests
{
    [Fact]
    public void EmpreinteDeRecherche_EstDeterministe()
    {
        var hasher = new HmacLookupHasher(TestKeys.Options());

        Assert.Equal(hasher.Hash("+237690000012"), hasher.Hash("+237690000012"));
        Assert.NotEqual(hasher.Hash("+237690000012"), hasher.Hash("+237690000013"));
    }

    [Fact]
    public void EmpreinteDeRecherche_DependDeLaCle()
    {
        var a = new HmacLookupHasher(TestKeys.Options());
        var b = new HmacLookupHasher(TestKeys.Options());

        Assert.NotEqual(a.Hash("+237690000012"), b.Hash("+237690000012"));
    }

    [Fact]
    public void EmpreinteDeSecret_SeVerifie()
    {
        var hasher = new PepperedSecretHasher(TestKeys.Options());
        var hash = hasher.Hash("K7Q4M92X");

        Assert.True(hasher.Verify("K7Q4M92X", hash));
        Assert.False(hasher.Verify("K7Q4M92Y", hash));
    }

    [Fact]
    public void Code_UtiliseUnAlphabetSansAmbiguite()
    {
        var generator = new SecretGenerator();

        for (var i = 0; i < 200; i++)
        {
            var code = generator.NewCode(8);
            Assert.Equal(8, code.Length);
            Assert.All(code, c => Assert.Contains(c, SecretGenerator.CodeAlphabet));
            Assert.DoesNotContain('0', code);
            Assert.DoesNotContain('O', code);
            Assert.DoesNotContain('1', code);
            Assert.DoesNotContain('I', code);
        }
    }

    [Fact]
    public void AlphabetDesCodes_A32SignesDistincts()
    {
        Assert.Equal(32, SecretGenerator.CodeAlphabet.Distinct().Count());
    }

    [Theory]
    [InlineData(128, 22)]
    [InlineData(256, 43)]
    public void Jeton_ALaBonneLongueur(int bits, int length)
    {
        var token = new SecretGenerator().NewToken(bits);

        Assert.Equal(length, token.Length);
        Assert.Matches("^[A-Za-z0-9_-]+$", token);
    }

    [Fact]
    public void CodeNumerique_ASixChiffres()
    {
        Assert.Matches("^[0-9]{6}$", new SecretGenerator().NewNumericCode(6));
    }
}
