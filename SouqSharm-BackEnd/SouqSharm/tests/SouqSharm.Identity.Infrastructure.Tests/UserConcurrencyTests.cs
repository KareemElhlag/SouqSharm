using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SouqSharm.Identity.Application.Abstractions;
using SouqSharm.Identity.Domain.Individuals;
using SouqSharm.Identity.Domain.Users;
using SouqSharm.Identity.Infrastructure.Persistence;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Identity.Infrastructure.Tests;

/// <summary>
/// The account row version (Version → xmin, shared convention) and the row lock used for failed logins (review C2),
/// on real PostgreSQL. Parallel tests start 20 operations behind one gate so they really overlap.
/// </summary>
public sealed class UserConcurrencyTests(IdentityDatabaseFixture fixture) : IClassFixture<IdentityDatabaseFixture>
{
    private const int Parallel = 20;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task StaleSave_OnSameAccount_Conflicts_AndReloadCountsBothFailures()
    {
        var individual = await AddAsync("concurrency@example.com");

        await using var first = Scope();
        await using var second = Scope();
        var a = await first.ServiceProvider.GetRequiredService<IUserRepository>().GetByIdAsync(individual.Id, Ct);
        var b = await second.ServiceProvider.GetRequiredService<IUserRepository>().GetByIdAsync(individual.Id, Ct);
        Assert.NotNull(a);
        Assert.NotNull(b);

        // Both requests saw 0 failures.
        a.RecordFailedLogin(TestData.Now);
        b.RecordFailedLogin(TestData.Now);
        await first.ServiceProvider.GetRequiredService<IIdentityUnitOfWork>().SaveChangesAsync(Ct);

        var secondUnitOfWork = second.ServiceProvider.GetRequiredService<IIdentityUnitOfWork>();
        await Assert.ThrowsAsync<ConcurrencyConflictException>(() => secondUnitOfWork.SaveChangesAsync(Ct));

        await secondUnitOfWork.ReloadAsync(b, Ct);
        b.RecordFailedLogin(TestData.Now);
        await secondUnitOfWork.SaveChangesAsync(Ct);

        Assert.Equal(2, (await ReadAsync(individual.Id)).FailedLoginCount);
    }

    [Fact]
    public async Task ParallelFailures_UnderTheRowLock_LockTheAccountExactlyOnce()
    {
        var individual = await AddAsync("parallel-lockout@example.com");
        using var gate = new Gate();
        var lockouts = 0;

        // Like LoginHandler: every request loaded the account before any of them saved, then records under the lock.
        var results = await Task.WhenAll(Enumerable.Range(0, Parallel).Select(_ => Task.Run(async () =>
        {
            await using var scope = Scope();
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IIdentityUnitOfWork>();
            var user = await scope.ServiceProvider.GetRequiredService<IUserRepository>().GetByIdAsync(individual.Id, Ct);
            await gate.WaitAsync();
            return await unitOfWork.ExecuteInTransactionAsync(
                async ct =>
                {
                    await unitOfWork.LockForUpdateAsync(user!, TimeSpan.FromSeconds(10), ct);
                    if (user!.IsLockedOut(TestData.Now))
                    {
                        return Result.Success(false);
                    }

                    user.RecordFailedLogin(TestData.Now);
                    await unitOfWork.SaveChangesAsync(ct);
                    if (user.IsLockedOut(TestData.Now))
                    {
                        Interlocked.Increment(ref lockouts);
                    }

                    return Result.Success(true);
                },
                cancellationToken: Ct);
        }, Ct)));

        // No request failed, exactly MaxFailedLoginAttempts were counted, the lockout happened once and holds.
        Assert.All(results, r => Assert.True(r.IsSuccess, r.IsFailure ? r.Error.Code : null));
        Assert.Equal(User.MaxFailedLoginAttempts, results.Count(r => r.Value));
        Assert.Equal(1, lockouts);
        var saved = await ReadAsync(individual.Id);
        Assert.True(saved.IsLockedOut(TestData.Now));
        Assert.Equal(0, saved.FailedLoginCount);
    }

    [Fact]
    public async Task ParallelEdits_OfAChildTableColumnOnly_StillConflict()
    {
        // TPT: avatar lives in "individuals", the row version in "users". The auditable columns (users.modified_at_utc)
        // make every change touch the users row, so parallel stale edits of a child-only column still conflict.
        var individual = await AddAsync("tpt-version@example.com");
        using var gate = new Gate();

        var outcomes = await Task.WhenAll(Enumerable.Range(0, Parallel).Select(i => Task.Run(async () =>
        {
            await using var scope = Scope();
            var db = scope.ServiceProvider.GetRequiredService<AccountsDbContext>();
            var loaded = await db.Individuals.SingleAsync(x => x.Id == individual.Id, Ct);
            await gate.WaitAsync();
            loaded.ChangeAvatar($"avatars/{i}.png");
            try
            {
                await db.SaveChangesAsync(Ct);
                return true;
            }
            catch (ConcurrencyConflictException)
            {
                return false;
            }
        }, Ct)));

        Assert.Equal(1, outcomes.Count(won => won));
        Assert.Equal(Parallel - 1, outcomes.Count(won => !won));
    }

    private async Task<Individual> AddAsync(string email)
    {
        var individual = TestData.NewIndividual(email);
        await using var scope = Scope();
        scope.ServiceProvider.GetRequiredService<IIndividualRepository>().Add(individual);
        await scope.ServiceProvider.GetRequiredService<IIdentityUnitOfWork>().SaveChangesAsync(Ct);
        return individual;
    }

    private async Task<User> ReadAsync(UserId id)
    {
        await using var check = Scope();
        return (await check.ServiceProvider.GetRequiredService<IUserRepository>().GetByIdAsync(id, Ct))!;
    }

    private AsyncServiceScope Scope()
    {
        if (fixture.SkipReason is not null)
        {
            Assert.Skip(fixture.SkipReason);
        }

        return fixture.Services!.CreateAsyncScope();
    }

    /// <summary>Releases every waiting task at the same moment once all of them are ready (a real overlap, not a loop).</summary>
    private sealed class Gate : IDisposable
    {
        private readonly TaskCompletionSource _open = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _waiting;

        public Task WaitAsync()
        {
            if (Interlocked.Increment(ref _waiting) == Parallel)
            {
                _open.TrySetResult();
            }

            return _open.Task;
        }

        public void Dispose() => _open.TrySetResult();
    }
}
