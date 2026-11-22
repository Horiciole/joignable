using Joignable.Domain.Audit;

namespace Joignable.Domain.Tests.Security;

public sealed class AuditChainTests
{
    private static readonly DateTimeOffset At = new(2026, 11, 22, 8, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Empreinte_DependDeLEmpreintePrecedente()
    {
        object?[] fields = [At, "a"];
        Assert.NotEqual(
            AuditChain.ComputeRowHash(AuditChain.Genesis, fields),
            AuditChain.ComputeRowHash(AuditChain.ComputeRowHash(AuditChain.Genesis, []), fields));
    }

    [Fact]
    public void ContenuCanonique_SansAmbiguiteDeDecoupage()
    {
        Assert.NotEqual(
            AuditChain.ComputeRowHash(AuditChain.Genesis, ["ab", "c"]),
            AuditChain.ComputeRowHash(AuditChain.Genesis, ["a", "bc"]));
        Assert.NotEqual(
            AuditChain.ComputeRowHash(AuditChain.Genesis, [null]),
            AuditChain.ComputeRowHash(AuditChain.Genesis, [""]));
    }

    [Fact]
    public void Date_TronqueeALaMicroseconde_EtIndependanteDuFuseau()
    {
        var precise = At.AddTicks(7);
        var local = At.ToOffset(TimeSpan.FromHours(1));

        Assert.Equal(At, AuditChain.Normalize(precise));
        Assert.Equal(
            AuditChain.ComputeRowHash(AuditChain.Genesis, [precise]),
            AuditChain.ComputeRowHash(AuditChain.Genesis, [local]));
    }
}
