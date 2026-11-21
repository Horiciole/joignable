using Joignable.Domain.Access;

namespace Joignable.Domain.Tests.Access;

public sealed class QuotaPolicyTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 21, 5, 30, 0, TimeSpan.Zero);
    private static readonly QuotaLimits Limits = new();

    [Theory]
    [InlineData(4, false)]
    [InlineData(5, true)]
    public void CompteAncien_CinqDemandesParJour(int requests, bool expected)
    {
        var usage = new QuotaUsage(Now.AddDays(-30), requests, 0);

        Assert.Equal(expected, QuotaPolicy.WouldExceed(usage, Limits, Now, isNewProfile: false));
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    public void CompteDeMoinsDeSeptJours_DeuxDemandesParJour(int requests, bool expected)
    {
        var usage = new QuotaUsage(Now.AddDays(-3), requests, 0);

        Assert.Equal(expected, QuotaPolicy.WouldExceed(usage, Limits, Now, isNewProfile: false));
    }

    [Fact]
    public void TroisProfilsDistinctsParHeure_BloqueUnQuatrieme()
    {
        var usage = new QuotaUsage(Now.AddDays(-30), 3, 3);

        Assert.True(QuotaPolicy.WouldExceed(usage, Limits, Now, isNewProfile: true));
        Assert.False(QuotaPolicy.WouldExceed(usage, Limits, Now, isNewProfile: false));
    }
}
