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

        Assert.True(user.Suspend(TestData.Now).IsSuccess);
        Assert.Equal(IdentityErrorCodes.User.Suspended, user.EnsureCanSignIn(TestData.Now).Error.Code);
        Assert.Equal(IdentityErrorCodes.User.InvalidTransition, user.Suspend(TestData.Now).Error.Code);

        Assert.True(user.Reactivate(TestData.Now).IsSuccess);
        Assert.True(user.Close(TestData.Now).IsSuccess);
        Assert.Equal(IdentityErrorCodes.User.Closed, user.EnsureCanSignIn(TestData.Now).Error.Code);
    }
}
