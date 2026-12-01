using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using SouqSharm.Identity.Application.Registration.Common;
using SouqSharm.Identity.Domain.Individuals;
using SouqSharm.Identity.Domain.Sessions;
using SouqSharm.Identity.Domain.Users;
using SouqSharm.Identity.Domain.ValueObjects;
using SouqSharm.Identity.Domain.Verification;
using SouqSharm.Identity.Infrastructure.Maintenance;
using SouqSharm.Identity.Infrastructure.Persistence;
using SouqSharm.SharedKernel.Primitives;

namespace SouqSharm.Identity.Infrastructure.Tests;

/// <summary>Review H4: the daily clean-up deletes only what is past retention, on real PostgreSQL.</summary>
public sealed class IdentityCleanupTests(IdentityDatabaseFixture fixture) : IClassFixture<IdentityDatabaseFixture>
{
    private const int RetentionDays = 30;
    private const int TtlDays = 7;

    private static readonly DateTimeOffset Now = TestData.Now;
    private static readonly DateTimeOffset Old = Now.AddDays(-RetentionDays - 1);
    private static readonly DateTimeOffset Recent = Now.AddDays(-RetentionDays + 1);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task RunOnce_DeletesOnlyRowsPastRetention_AndReleasesAbandonedRegistrations()
    {
        var owner = NewUser("cleanup-owner@example.com");
        owner.ConfirmEmail();
        var abandoned = NewUser("cleanup-abandoned@example.com");
        var fresh = NewUser("cleanup-fresh@example.com");

        var oldCode = Code(owner, Old);
        var recentCode = Code(owner, Recent);

        var revokedOld = Session(owner, Now.AddDays(-60));
        revokedOld.Revoke(SessionRevokeReason.Logout, Old);
        var revokedOldToken = Token(revokedOld, Now.AddDays(-60));
        var expiredSession = Session(owner, Now.AddDays(-200), lifetimeDays: 90);
        var live = Session(owner, Now.AddDays(-50), lifetimeDays: 90);
        var liveExpiredToken = Token(live, Now.AddDays(-50), lifetimeDays: 10);
        var liveValidToken = Token(live, Now.AddDays(-1), lifetimeDays: 30);

        await using (var scope = Scope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AccountsDbContext>();
            db.Individuals.AddRange(owner, abandoned, fresh);
            db.OneTimeCodes.AddRange(oldCode, recentCode);
            db.Sessions.AddRange(revokedOld, expiredSession, live);
            db.RefreshTokens.AddRange(revokedOldToken, liveExpiredToken, liveValidToken);
            await db.SaveChangesAsync(Ct);

            // The auditable interceptor stamps CreatedAtUtc with the real clock; move the accounts back in time.
            await BackdateAsync(db, owner, Now.AddDays(-100));
            await BackdateAsync(db, abandoned, Now.AddDays(-TtlDays - 1));
            await BackdateAsync(db, fresh, Now.AddDays(-TtlDays + 1));
        }

        var result = await Cleanup().RunOnceAsync(Now, Ct);

        await using var check = Scope();
        var read = check.ServiceProvider.GetRequiredService<AccountsDbContext>();
        Assert.False(await read.OneTimeCodes.AnyAsync(c => c.Id == oldCode.Id, Ct));
        Assert.True(await read.OneTimeCodes.AnyAsync(c => c.Id == recentCode.Id, Ct));

        Assert.False(await read.Sessions.AnyAsync(s => s.Id == revokedOld.Id, Ct));
        Assert.False(await read.Sessions.AnyAsync(s => s.Id == expiredSession.Id, Ct));
        Assert.True(await read.Sessions.AnyAsync(s => s.Id == live.Id, Ct));

        Assert.False(await read.RefreshTokens.AnyAsync(t => t.Id == revokedOldToken.Id, Ct)); // cascade with its session
        Assert.False(await read.RefreshTokens.AnyAsync(t => t.Id == liveExpiredToken.Id, Ct));
        Assert.True(await read.RefreshTokens.AnyAsync(t => t.Id == liveValidToken.Id, Ct));

        Assert.False(await read.Users.AnyAsync(u => u.Id == abandoned.Id, Ct)); // soft-deleted: hidden by the filter
        Assert.True(await read.Users.IgnoreQueryFilters().AnyAsync(u => u.Id == abandoned.Id && u.IsDeleted, Ct));
        Assert.True(await read.Users.AnyAsync(u => u.Id == fresh.Id, Ct));
        Assert.True(await read.Users.AnyAsync(u => u.Id == owner.Id, Ct));

        Assert.Equal(1, result.Codes);
        Assert.Equal(2, result.Sessions);
        Assert.Equal(1, result.AbandonedAccounts);
    }

    [Fact]
    public async Task RunOnce_Twice_SecondRunRemovesNothing()
    {
        var owner = NewUser("cleanup-twice@example.com");
        owner.ConfirmEmail();
        await using (var scope = Scope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AccountsDbContext>();
            db.Individuals.Add(owner);
            db.OneTimeCodes.Add(Code(owner, Old));
            await db.SaveChangesAsync(Ct);
        }

        var cleanup = Cleanup();
        await cleanup.RunOnceAsync(Now, Ct);
        var second = await cleanup.RunOnceAsync(Now, Ct);

        Assert.Equal(new IdentityCleanupResult(0, 0, 0, 0), second);
    }

    private static Individual NewUser(string email) =>
        Individual.Register(
            TestData.EmailOf(email), TestData.NextPhone(), "hash", PersonName.Create("Mona", "Hassan").Value, LanguageCode.Arabic, Now);

    private static OneTimeCode Code(User user, DateTimeOffset expiresAt) =>
        OneTimeCode.Issue(user.Id, OtpPurpose.EmailVerification, OtpChannel.Email, "cleanup@example.com", Guid.NewGuid().ToString("N"), expiresAt.AddMinutes(-10), TimeSpan.FromMinutes(10));

    private static UserSession Session(User user, DateTimeOffset startedAt, int lifetimeDays = 365) =>
        UserSession.Start(user, ClientType.Web, new ClientDevice(null, null), startedAt, TimeSpan.FromDays(lifetimeDays));

    private static RefreshToken Token(UserSession session, DateTimeOffset issuedAt, int lifetimeDays = 365) =>
        RefreshToken.Issue(session, Guid.NewGuid().ToString("N"), issuedAt, TimeSpan.FromDays(lifetimeDays));

    private static Task<int> BackdateAsync(AccountsDbContext db, User user, DateTimeOffset createdAt) =>
        db.Users.Where(u => u.Id == user.Id).ExecuteUpdateAsync(set => set.SetProperty(u => u.CreatedAtUtc, createdAt), Ct);

    private IdentityCleanup Cleanup() =>
        new(
            fixture.Services!.GetRequiredService<IServiceScopeFactory>(),
            new IdentityCleanupSettings { RetentionDays = RetentionDays },
            new RegistrationSettings { UnverifiedAccountTtlDays = TtlDays },
            NullLogger<IdentityCleanup>.Instance);

    private AsyncServiceScope Scope()
    {
        if (fixture.SkipReason is not null)
        {
            Assert.Skip(fixture.SkipReason);
        }

        return fixture.Services!.CreateAsyncScope();
    }
}
