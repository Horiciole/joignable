using Joignable.Domain.Profiles;

namespace Joignable.Domain.Tests.Profiles;

public sealed class ProfileTests
{
    [Theory]
    [InlineData("Évélyne", "evelyne")]
    [InlineData("  Ngo   Mbarga ", "ngo mbarga")]
    [InlineData("YAOUNDÉ", "yaounde")]
    [InlineData("Ébolowa-Ville", "ebolowa-ville")]
    public void Normalize_SansAccentsEnMinuscules(string input, string expected)
    {
        Assert.Equal(expected, Profile.Normalize(input));
    }

    [Fact]
    public void Create_NettoieLesEspacesEtRefuseLesNomsTropLongsOuVides()
    {
        var now = DateTimeOffset.UtcNow;
        var profile = Profile.Create(Guid.NewGuid(), " Awa ", "Ngo  Mbarga", "Yaoundé", false, new string('t', 22), "ABCDEFGH", now);

        Assert.Equal("Awa", profile.FirstName);
        Assert.Equal("Ngo Mbarga", profile.LastName);
        Assert.Throws<ArgumentException>(() => Profile.Create(Guid.NewGuid(), " ", "Ngo", "Yaoundé", false, "t", "c", now));
        Assert.Throws<ArgumentException>(() => Profile.Create(Guid.NewGuid(), new string('a', 81), "Ngo", "Yaoundé", false, "t", "c", now));
    }
}
