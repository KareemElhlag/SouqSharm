using Microsoft.Extensions.DependencyInjection;
using SouqSharm.Identity.Application.Abstractions;
using SouqSharm.Identity.Domain.Users;
using SouqSharm.SharedKernel.Abstractions;

namespace SouqSharm.Identity.Infrastructure.Tests;

/// <summary>
/// The users row version (PostgreSQL xmin): two requests that read the same account cannot both save, so parallel
/// failed logins can no longer overwrite each other's count and skip the lockout (review finding C2).
/// </summary>
public sealed class UserConcurrencyTests(IdentityDatabaseFixture fixture) : IClassFixture<IdentityDatabaseFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task StaleSave_OnSameAccount_Conflicts_AndReloadCountsBothFailures()
    {
        var individual = TestData.NewIndividual("concurrency@example.com");
        await using (var scope = Scope())
        {
            scope.ServiceProvider.GetRequiredService<IIndividualRepository>().Add(individual);
            await scope.ServiceProvider.GetRequiredService<IIdentityUnitOfWork>().SaveChangesAsync(Ct);
        }

        await using var first = Scope();
        await using var second = Scope();
        var firstUsers = first.ServiceProvider.GetRequiredService<IUserRepository>();
        var secondUsers = second.ServiceProvider.GetRequiredService<IUserRepository>();
        var a = await firstUsers.GetByIdAsync(individual.Id, Ct);
        var b = await secondUsers.GetByIdAsync(individual.Id, Ct);
        Assert.NotNull(a);
        Assert.NotNull(b);

        // Both requests saw 0 failures.
        a.RecordFailedLogin(TestData.Now);
        b.RecordFailedLogin(TestData.Now);
        await first.ServiceProvider.GetRequiredService<IIdentityUnitOfWork>().SaveChangesAsync(Ct);

        var secondUnitOfWork = second.ServiceProvider.GetRequiredService<IIdentityUnitOfWork>();
        await Assert.ThrowsAsync<ConcurrencyConflictException>(() => secondUnitOfWork.SaveChangesAsync(Ct));

        // What FailedLogins does: reload the fresh row, apply the failure again, save.
        await secondUsers.ReloadAsync(b, Ct);
        b.RecordFailedLogin(TestData.Now);
        await secondUnitOfWork.SaveChangesAsync(Ct);

        await using var check = Scope();
        var saved = await check.ServiceProvider.GetRequiredService<IUserRepository>().GetByIdAsync(individual.Id, Ct);
        Assert.Equal(2, saved!.FailedLoginCount);
    }

    [Fact]
    public async Task FiveFailures_FromParallelReaders_StillLockTheAccount()
    {
        var individual = TestData.NewIndividual("parallel-lockout@example.com");
        await using (var scope = Scope())
        {
            scope.ServiceProvider.GetRequiredService<IIndividualRepository>().Add(individual);
            await scope.ServiceProvider.GetRequiredService<IIdentityUnitOfWork>().SaveChangesAsync(Ct);
        }

        // Five "requests" all read the account before any of them saves.
        var scopes = new List<AsyncServiceScope>();
        var users = new List<(IUserRepository Users, IIdentityUnitOfWork UnitOfWork, User User)>();
        for (var i = 0; i < User.MaxFailedLoginAttempts; i++)
        {
            var scope = Scope();
            scopes.Add(scope);
            var repository = scope.ServiceProvider.GetRequiredService<IUserRepository>();
            var user = await repository.GetByIdAsync(individual.Id, Ct);
            users.Add((repository, scope.ServiceProvider.GetRequiredService<IIdentityUnitOfWork>(), user!));
        }

        try
        {
            foreach (var (repository, unitOfWork, user) in users)
            {
                for (var attempt = 1; ; attempt++)
                {
                    user.RecordFailedLogin(TestData.Now);
                    try
                    {
                        await unitOfWork.SaveChangesAsync(Ct);
                        break;
                    }
                    catch (ConcurrencyConflictException) when (attempt < 5)
                    {
                        await repository.ReloadAsync(user, Ct);
                    }
                }
            }
        }
        finally
        {
            foreach (var scope in scopes)
            {
                await scope.DisposeAsync();
            }
        }

        await using var check = Scope();
        var saved = await check.ServiceProvider.GetRequiredService<IUserRepository>().GetByIdAsync(individual.Id, Ct);
        Assert.True(saved!.IsLockedOut(TestData.Now));
    }

    private AsyncServiceScope Scope()
    {
        if (fixture.SkipReason is not null)
        {
            Assert.Skip(fixture.SkipReason);
        }

        return fixture.Services!.CreateAsyncScope();
    }
}
