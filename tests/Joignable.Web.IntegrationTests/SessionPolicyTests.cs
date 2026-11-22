using Joignable.Domain.Enums;
using Joignable.Web.Account;

namespace Joignable.Web.IntegrationTests;

public sealed class SessionPolicyTests
{
    [Theory]
    [InlineData(new[] { UserRole.Holder }, 30 * 24, true)]
    [InlineData(new[] { UserRole.Requester }, 12, false)]
    [InlineData(new[] { UserRole.Holder, UserRole.Requester }, 12, false)]
    [InlineData(new[] { UserRole.SuperAdmin }, 2, false)]
    [InlineData(new[] { UserRole.Holder, UserRole.SuperAdmin }, 2, false)]
    [InlineData(new UserRole[0], 12, false)]
    public void DureeSelonLeRole_LaPlusStricteLEmporte(UserRole[] roles, int hours, bool sliding)
    {
        var (lifetime, isSliding) = SessionPolicy.For(roles);

        Assert.Equal(TimeSpan.FromHours(hours), lifetime);
        Assert.Equal(sliding, isSliding);
    }
}
