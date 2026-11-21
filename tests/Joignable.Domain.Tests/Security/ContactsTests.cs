using Joignable.Infrastructure.Contacts;

namespace Joignable.Domain.Tests.Security;

public sealed class ContactsTests
{
    private readonly PhoneNormalizer _normalizer = new();
    private readonly ContactMasker _masker = new();

    [Theory]
    [InlineData("+237 6 90 00 00 12", "+237690000012")]
    [InlineData("690000012", "+237690000012")]
    [InlineData("00237690000012", "+237690000012")]
    [InlineData("+33 6 12 34 56 78", "+33612345678")]
    public void Normalisation_EnE164(string input, string expected)
    {
        Assert.True(_normalizer.TryNormalize(input, out var e164));
        Assert.Equal(expected, e164);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("12")]
    public void Normalisation_RefuseLesNumerosInvalides(string? input)
    {
        Assert.False(_normalizer.TryNormalize(input, out _));
    }

    [Fact]
    public void Masquage_DuTelephone()
    {
        Assert.Equal("+237 6•• ••• •12", _masker.MaskPhone("+237690000012"));
    }

    [Fact]
    public void Masquage_DeLEmail()
    {
        Assert.Equal("m•••@g•••.com", _masker.MaskEmail("marie.ngo@gmail.com"));
    }
}
