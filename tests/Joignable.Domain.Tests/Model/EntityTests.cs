using Joignable.Domain.Enums;
using Joignable.Domain.Invites;
using Joignable.Domain.Users;
using Joignable.Domain.Verifications;

namespace Joignable.Domain.Tests.Model;

public sealed class EntityTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 22, 8, 0, 0, TimeSpan.Zero);

    private static Verification NewVerification() => Verification.Create(
        VerificationPurpose.Login, null, [1], [2], VerificationChannel.WhatsApp, Now, TimeSpan.FromMinutes(30));

    [Fact]
    public void Verification_EchoueAuCinquiemeEssai()
    {
        var v = NewVerification();
        for (var i = 0; i < Verification.MaxAttempts - 1; i++)
        {
            v.RegisterFailedAttempt(Now);
        }

        Assert.Equal(VerificationStatus.Pending, v.Status);
        v.RegisterFailedAttempt(Now);
        Assert.Equal(VerificationStatus.Failed, v.Status);
        Assert.False(v.TryVerify("m", Now));
    }

    [Fact]
    public void Verification_ExpireeNeSeValidePas()
    {
        var v = NewVerification();
        Assert.False(v.TryVerify("m", Now.AddMinutes(30)));
        Assert.Equal(VerificationStatus.Expired, v.Status);
        Assert.Null(v.ProviderMessageId);
    }

    [Fact]
    public void Verification_ValideeGardeLIdentifiantDuMessage()
    {
        var v = NewVerification();
        Assert.True(v.TryVerify("wamid.1", Now.AddMinutes(1)));
        Assert.Equal(VerificationStatus.Verified, v.Status);
        Assert.Equal("wamid.1", v.ProviderMessageId);
        Assert.False(v.TryVerify("wamid.2", Now.AddMinutes(2)));
    }

    [Fact]
    public void User_ChangementDeStatut_RenouvelleLeSecurityStamp()
    {
        var user = User.Create(Guid.CreateVersion7(), [1], [2], Now);
        var stamp = user.SecurityStamp;

        user.ChangeStatus(UserStatus.Suspended);

        Assert.NotEqual(stamp, user.SecurityStamp);
    }

    [Fact]
    public void User_RolesSansDoublon_EtEmailRedevientNonVerifie()
    {
        var user = User.Create(Guid.CreateVersion7(), [1], [2], Now);
        user.AddRole(UserRole.Holder);
        user.AddRole(UserRole.Holder);
        Assert.Single(user.Roles);

        user.SetEmail([3], [4]);
        user.MarkEmailVerified(Now);
        user.SetEmail([5], [6]);
        Assert.Null(user.EmailVerifiedAt);
        Assert.Throws<ArgumentException>(() => user.SetEmail([7], null));
    }

    [Fact]
    public void PilotInvite_ExpireeOuUtiliseeEstRefusee()
    {
        var invite = PilotInvite.Create([1], null, Now.AddDays(1), Now);
        Assert.False(invite.TryUse(Guid.CreateVersion7(), Now.AddDays(1)));
        Assert.True(invite.TryUse(Guid.CreateVersion7(), Now));
        Assert.False(invite.IsUsableAt(Now));
    }

    [Fact]
    public void Verification_UtiliseeUneSeuleFoisEtSeulementApresReussite()
    {
        var now = new DateTimeOffset(2026, 11, 22, 6, 0, 0, TimeSpan.Zero);
        var verification = Joignable.Domain.Verifications.Verification.Create(
            Joignable.Domain.Enums.VerificationPurpose.Login, null, [1], [2],
            Joignable.Domain.Enums.VerificationChannel.WhatsApp, now, TimeSpan.FromMinutes(30));

        Assert.False(verification.TryConsume(now, TimeSpan.FromMinutes(10)));
        Assert.True(verification.TryVerify("wamid.1", now.AddMinutes(1)));
        Assert.False(verification.TryConsume(now.AddMinutes(12), TimeSpan.FromMinutes(10)));
        Assert.True(verification.TryConsume(now.AddMinutes(5), TimeSpan.FromMinutes(10)));
        Assert.False(verification.TryConsume(now.AddMinutes(6), TimeSpan.FromMinutes(10)));
    }
}

