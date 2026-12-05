using SouqSharm.Identity.Domain.Errors;
using SouqSharm.Identity.Domain.Users;
using SouqSharm.Identity.Domain.Users.Events;

namespace SouqSharm.Identity.Domain.UnitTests;

public sealed class UserTests
{
    [Fact]
    public void NewUser_IsActive_AndCanSignIn()
    {
        var user = TestData.NewIndividual();

        Assert.Equal(UserStatus.Active, user.Status);
        Assert.Equal(AccountType.Individual, user.AccountType);
        Assert.True(user.EnsureCanSignIn(TestData.Now).IsSuccess);
    }

    [Fact]
    public void FiveFailedLogins_LockTheAccount_ForFifteenMinutes()
    {
        var user = TestData.NewIndividual();
        user.ClearDomainEvents();

        for (var i = 0; i < User.MaxFailedLoginAttempts; i++)
        {
            user.RecordFailedLogin(TestData.Now);
        }

        var signIn = user.EnsureCanSignIn(TestData.Now.AddMinutes(1));
        Assert.Equal(IdentityErrorCodes.User.LockedOut, signIn.Error.Code);
        Assert.Equal("2026-11-29 10:15 UTC", signIn.Error.Parameters["until"]);
        Assert.IsType<UserLockedOut>(Assert.Single(user.DomainEvents));

        Assert.True(user.EnsureCanSignIn(TestData.Now.AddMinutes(16)).IsSuccess);
    }

    [Fact]
    public void SuccessfulLogin_ResetsFailures()
    {
        var user = TestData.NewIndividual();
        user.RecordFailedLogin(TestData.Now);
        user.RecordFailedLogin(TestData.Now);

        user.RecordSuccessfulLogin(TestData.Now);

        Assert.Equal(0, user.FailedLoginCount);
        Assert.Equal(TestData.Now, user.LastLoginAtUtc);
    }

    [Fact]
    public void ChangePassword_RotatesSecurityStamp()
    {
        var user = TestData.NewIndividual();
        var oldStamp = user.SecurityStamp;

        user.ChangePassword("new-hash", TestData.Now);

        Assert.Equal("new-hash", user.PasswordHash);
        Assert.NotEqual(oldStamp, user.SecurityStamp);
        Assert.Contains(user.DomainEvents, e => e is PasswordChanged);
    }

    [Fact]
    public void Suspend_Reactivate_Close_FollowAllowedTransitions()
    {
        var user = TestData.NewIndividual();

        Assert.True(user.Suspend("fraud report", TestData.Staff, TestData.Now).IsSuccess);
        Assert.Equal(IdentityErrorCodes.User.Suspended, user.EnsureCanSignIn(TestData.Now).Error.Code);
        Assert.Equal(IdentityErrorCodes.User.InvalidTransition, user.Suspend("again", TestData.Staff, TestData.Now).Error.Code);

        Assert.True(user.Reactivate(TestData.Staff, TestData.Now).IsSuccess);
        Assert.True(user.Close(TestData.Now).IsSuccess);
        Assert.Equal(IdentityErrorCodes.User.Closed, user.EnsureCanSignIn(TestData.Now).Error.Code);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public void Suspend_NeedsAReason(string? reason)
    {
        var user = TestData.NewIndividual();

        Assert.Equal(IdentityErrorCodes.User.ReasonRequired, user.Suspend(reason, TestData.Staff, TestData.Now).Error.Code);
        Assert.Equal(IdentityErrorCodes.User.ReasonRequired, user.Suspend(new string('x', User.MaxSuspensionReasonLength + 1), TestData.Staff, TestData.Now).Error.Code);
        Assert.Equal(UserStatus.Active, user.Status);
    }

    [Fact]
    public void Suspend_RecordsReasonAndActor_AndEndsSessions_ReactivateClearsThem()
    {
        var user = TestData.NewIndividual();
        var stamp = user.SecurityStamp;

        user.Suspend("  spam  ", TestData.Staff, TestData.Now);

        Assert.Equal(("spam", TestData.Staff, TestData.Now), (user.SuspensionReason, user.SuspendedBy, user.SuspendedAtUtc));
        Assert.NotEqual(stamp, user.SecurityStamp);
        var suspended = Assert.IsType<UserSuspended>(user.DomainEvents.Last());
        Assert.Equal(("spam", TestData.Staff), (suspended.Reason, suspended.ActorId));

        user.Reactivate(TestData.Staff, TestData.Now);

        Assert.Null(user.SuspensionReason);
        Assert.Null(user.SuspendedBy);
        Assert.Null(user.SuspendedAtUtc);
        Assert.IsType<UserReactivated>(user.DomainEvents.Last());
    }
}
