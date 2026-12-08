using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Errors;
using SouqSharm.SharedKernel.Infrastructure.Persistence;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.SharedKernel.Infrastructure.Tests;

/// <summary>
/// The shared concurrency tools on real PostgreSQL 18 (docs/build/12-concurrency-and-transactions.md). Every scenario
/// starts 20 operations, each with its own scope/DbContext/connection, and releases them together through a gate.
/// </summary>
public sealed class ConcurrencyTests(PostgresFixture fixture) : IClassFixture<PostgresFixture>
{
    private const int Parallel = 20;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task LostUpdate_IsPrevented_WithoutRetry()
    {
        await using var provider = await BuildProviderAsync();
        var id = await NewCounterAsync(provider);
        var gate = new Gate(Parallel);

        var results = await RunParallelAsync(provider, async db => await db.ExecuteInTransactionAsync(
            async ct =>
            {
                var counter = await db.Counters.SingleAsync(c => c.Id == id, ct);
                await gate.WaitAsync();
                counter.Increment();
                await db.SaveChangesAsync(ct);
                return Result.Success();
            },
            new TransactionOptions { RetryOnConflict = false },
            Ct));

        // Everyone read 0: one save wins, the other 19 are refused instead of silently writing 1 again.
        Assert.Equal(1, results.Count(r => r.IsSuccess));
        Assert.All(results.Where(r => r.IsFailure), r => Assert.Equal(SharedKernelErrorCodes.General.Conflict, r.Error.Code));
        Assert.Equal(1, await ValueAsync(provider, id));
    }

    [Fact]
    public async Task Retry_AppliesEveryUpdate()
    {
        await using var provider = await BuildProviderAsync();
        var id = await NewCounterAsync(provider);
        var gate = new Gate(Parallel);
        var attempts = 0;

        var results = await RunParallelAsync(provider, async db => await db.ExecuteInTransactionAsync(
            async ct =>
            {
                Interlocked.Increment(ref attempts);
                var counter = await db.Counters.SingleAsync(c => c.Id == id, ct);
                await gate.WaitAsync();
                counter.Increment();
                await db.SaveChangesAsync(ct);
                return Result.Success();
            },
            new TransactionOptions { MaxRetries = 40 },
            Ct));

        Assert.All(results, r => Assert.True(r.IsSuccess, r.IsFailure ? r.Error.Code : null));
        Assert.Equal(Parallel, await ValueAsync(provider, id));
        Assert.True(attempts > Parallel, $"expected retries, saw {attempts} attempts");
    }

    [Fact]
    public async Task Retry_IsBounded()
    {
        await using var provider = await BuildProviderAsync();
        var id = await NewCounterAsync(provider);
        var gate = new Gate(Parallel);

        var results = await RunParallelAsync(provider, async db => await db.ExecuteInTransactionAsync(
            async ct =>
            {
                var counter = await db.Counters.SingleAsync(c => c.Id == id, ct);
                await gate.WaitAsync();
                counter.Increment();
                await db.SaveChangesAsync(ct);
                return Result.Success();
            },
            new TransactionOptions { MaxRetries = 1 },
            Ct));

        var successes = results.Count(r => r.IsSuccess);
        Assert.True(results.Count(r => r.IsFailure) > 0, "one retry cannot satisfy 20 writers of one row");
        Assert.All(results.Where(r => r.IsFailure), r => Assert.Equal(SharedKernelErrorCodes.General.Conflict, r.Error.Code));
        Assert.Equal(successes, await ValueAsync(provider, id));
    }

    [Fact]
    public async Task Serializable_ReadThenInsert_KeepsTheRule()
    {
        // Rule: at most one product per slot name. A check-then-insert with no row to lock: Serializable makes the losers
        // fail with 40001; the retry re-reads and sees the slot taken.
        await using var provider = await BuildProviderAsync();
        var slot = "slot-" + Guid.NewGuid().ToString("N");
        var full = new Error(SharedKernelErrorCodes.General.Duplicate);
        var gate = new Gate(Parallel);

        var results = await RunParallelAsync(provider, async db => await db.ExecuteInTransactionAsync(
            async ct =>
            {
                var taken = await db.Products.AnyAsync(p => p.Name == slot, ct);
                await gate.WaitAsync();
                if (taken)
                {
                    return Result.Failure(full);
                }

                db.Products.Add(new Product(Guid.NewGuid(), slot));
                await db.SaveChangesAsync(ct);
                return Result.Success();
            },
            new TransactionOptions { Isolation = TransactionIsolation.Serializable, MaxRetries = 40 },
            Ct));

        Assert.Equal(1, results.Count(r => r.IsSuccess));
        Assert.All(results.Where(r => r.IsFailure), r => Assert.Contains(r.Error.Code, new[] { SharedKernelErrorCodes.General.Duplicate, SharedKernelErrorCodes.General.Conflict }));
        await using var scope = provider.CreateAsyncScope();
        Assert.Equal(1, await scope.ServiceProvider.GetRequiredService<CatalogDbContext>().Products.CountAsync(p => p.Name == slot, Ct));
    }

    [Fact]
    public async Task PostCommitActions_RunOncePerCommit_EvenAfterRetries()
    {
        await using var provider = await BuildProviderAsync();
        var id = await NewCounterAsync(provider);
        var gate = new Gate(Parallel);
        var sideEffects = 0;

        var results = await RunParallelAsync(provider, async db => await db.ExecuteInTransactionAsync(
            async ct =>
            {
                var counter = await db.Counters.SingleAsync(c => c.Id == id, ct);
                await gate.WaitAsync();
                counter.Increment();
                await db.SaveChangesAsync(ct);
                db.EnqueuePostCommitAction(_ =>
                {
                    Interlocked.Increment(ref sideEffects);
                    return Task.CompletedTask;
                });
                return Result.Success();
            },
            new TransactionOptions { MaxRetries = 40 },
            Ct));

        Assert.All(results, r => Assert.True(r.IsSuccess));
        Assert.Equal(Parallel, sideEffects);
    }

    [Fact]
    public async Task RowLock_Waits_ThenEveryoneApplies()
    {
        await using var provider = await BuildProviderAsync();
        var id = await NewCounterAsync(provider);
        var held = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var holder = HoldRowLockAsync(provider, id, TimeSpan.FromMilliseconds(300), held);
        await held.Task;

        var results = await RunParallelAsync(provider, async db => await db.ExecuteInTransactionAsync(
            async ct =>
            {
                var counter = await db.Counters.SingleAsync(c => c.Id == id, ct);
                await db.LockForUpdateAsync(counter, TimeSpan.FromSeconds(10), ct);
                counter.Increment();
                await db.SaveChangesAsync(ct);
                return Result.Success();
            },
            new TransactionOptions { RetryOnConflict = false },
            Ct));
        await holder;

        // The lock re-reads the row: no conflicts, no retries, nobody lost.
        Assert.All(results, r => Assert.True(r.IsSuccess, r.IsFailure ? r.Error.Code : null));
        Assert.Equal(Parallel, await ValueAsync(provider, id));
    }

    [Fact]
    public async Task RowLock_TimesOut_AsBusy()
    {
        await using var provider = await BuildProviderAsync();
        var id = await NewCounterAsync(provider);
        var held = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var holder = HoldRowLockAsync(provider, id, TimeSpan.FromSeconds(3), held);
        await held.Task;
        var watch = Stopwatch.StartNew();

        var results = await RunParallelAsync(provider, async db => await db.ExecuteInTransactionAsync(
            async ct =>
            {
                var counter = await db.Counters.SingleAsync(c => c.Id == id, ct);
                await db.LockForUpdateAsync(counter, TimeSpan.FromMilliseconds(200), ct);
                counter.Increment();
                await db.SaveChangesAsync(ct);
                return Result.Success();
            },
            cancellationToken: Ct));
        watch.Stop();
        await holder;

        Assert.All(results, r => Assert.Equal(SharedKernelErrorCodes.General.Busy, r.Error.Code));
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(2.5), $"waiters should give up after ~200 ms, took {watch.Elapsed}");
        Assert.Equal(0, await ValueAsync(provider, id));
    }

    [Fact]
    public async Task RowLock_OutsideATransaction_Throws()
    {
        await using var provider = await BuildProviderAsync();
        var id = await NewCounterAsync(provider);
        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
        var counter = await db.Counters.SingleAsync(c => c.Id == id, Ct);

        await Assert.ThrowsAsync<InvalidOperationException>(() => db.LockForUpdateAsync(counter, cancellationToken: Ct));
    }

    [Fact]
    public async Task AtomicUpdate_CountsEveryIncrement()
    {
        await using var provider = await BuildProviderAsync();
        var id = await NewCounterAsync(provider);
        var gate = new Gate(Parallel);

        var updated = await RunParallelAsync(provider, async db =>
        {
            await gate.WaitAsync();
            return await db.AtomicUpdateAsync<Counter>(c => c.Id == id, set => set.SetProperty(c => c.Value, c => c.Value + 1), Ct);
        });

        Assert.All(updated, rows => Assert.Equal(1, rows));
        Assert.Equal(Parallel, await ValueAsync(provider, id));
    }

    [Fact]
    public async Task AdvisoryLock_SameKey_RunsOneAtATime()
    {
        await using var provider = await BuildProviderAsync();
        var key = "test:advisory:" + Guid.NewGuid().ToString("N");
        var gate = new Gate(Parallel);
        var inside = 0;
        var maxInside = 0;

        var results = await RunParallelAsync(provider, async db =>
        {
            await gate.WaitAsync();
            return await db.ExecuteInTransactionAsync(
                async ct =>
                {
                    await db.AcquireAdvisoryLockAsync(key, TimeSpan.FromSeconds(20), ct);
                    var now = Interlocked.Increment(ref inside);
                    InterlockedMax(ref maxInside, now);
                    await Task.Delay(20, ct);
                    Interlocked.Decrement(ref inside);
                    return Result.Success();
                },
                cancellationToken: Ct);
        });

        Assert.All(results, r => Assert.True(r.IsSuccess, r.IsFailure ? r.Error.Code : null));
        Assert.Equal(1, maxInside);
    }

    [Fact]
    public async Task AdvisoryLock_DifferentKeys_DoNotWaitForEachOther()
    {
        await using var provider = await BuildProviderAsync();
        var prefix = "test:advisory:" + Guid.NewGuid().ToString("N") + ":";
        var gate = new Gate(Parallel);
        var inside = 0;
        var maxInside = 0;
        var index = 0;

        await RunParallelAsync(provider, async db =>
        {
            var key = prefix + Interlocked.Increment(ref index);
            await gate.WaitAsync();
            return await db.ExecuteInTransactionAsync(
                async ct =>
                {
                    await db.AcquireAdvisoryLockAsync(key, cancellationToken: ct);
                    InterlockedMax(ref maxInside, Interlocked.Increment(ref inside));
                    await Task.Delay(300, ct);
                    Interlocked.Decrement(ref inside);
                    return Result.Success();
                },
                cancellationToken: Ct);
        });

        Assert.True(maxInside > 1, $"different keys should overlap, max inside was {maxInside}");
    }

    [Fact]
    public async Task AdvisoryLock_TimesOut_AsBusy()
    {
        await using var provider = await BuildProviderAsync();
        var key = "test:advisory:" + Guid.NewGuid().ToString("N");
        var held = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var holder = Task.Run(async () =>
        {
            await using var scope = provider.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
            await db.ExecuteInTransactionAsync(
                async ct =>
                {
                    await db.AcquireAdvisoryLockAsync(key, cancellationToken: ct);
                    held.TrySetResult();

                    // Held until every attempt has finished (not a fixed delay), so no attempt can find it free.
                    await release.Task.WaitAsync(ct);
                    return Result.Success();
                },
                cancellationToken: Ct);
        }, Ct);
        await held.Task;

        Result[] results;
        try
        {
            results = await RunParallelAsync(provider, async db => await db.ExecuteInTransactionAsync(
                async ct =>
                {
                    await db.AcquireAdvisoryLockAsync(key, TimeSpan.FromMilliseconds(200), ct);
                    return Result.Success();
                },
                cancellationToken: Ct));
        }
        finally
        {
            // Released only after Task.WhenAll in RunParallelAsync has completed (or failed).
            release.TrySetResult();
        }

        await holder;

        Assert.All(results, r => Assert.Equal(SharedKernelErrorCodes.General.Busy, r.Error.Code));
    }

    private static void InterlockedMax(ref int target, int value)
    {
        int current;
        while (value > (current = Volatile.Read(ref target)) && Interlocked.CompareExchange(ref target, value, current) != current)
        {
        }
    }

    private static async Task<T[]> RunParallelAsync<T>(ServiceProvider provider, Func<CatalogDbContext, Task<T>> work) =>
        await Task.WhenAll(Enumerable.Range(0, Parallel).Select(_ => Task.Run(
            async () =>
            {
                await using var scope = provider.CreateAsyncScope();
                return await work(scope.ServiceProvider.GetRequiredService<CatalogDbContext>());
            },
            Ct)));

    private static Task HoldRowLockAsync(ServiceProvider provider, Guid id, TimeSpan holdFor, TaskCompletionSource held) => Task.Run(
        async () =>
        {
            await using var scope = provider.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
            await db.ExecuteInTransactionAsync(
                async ct =>
                {
                    var counter = await db.Counters.SingleAsync(c => c.Id == id, ct);
                    await db.LockForUpdateAsync(counter, cancellationToken: ct);
                    held.TrySetResult();
                    await Task.Delay(holdFor, ct);
                    return Result.Success();
                },
                cancellationToken: Ct);
        },
        Ct);

    private static async Task<Guid> NewCounterAsync(ServiceProvider provider)
    {
        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
        var counter = new Counter(Guid.NewGuid());
        db.Counters.Add(counter);
        await db.SaveChangesAsync(Ct);
        return counter.Id;
    }

    private static async Task<int> ValueAsync(ServiceProvider provider, Guid id)
    {
        await using var scope = provider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<CatalogDbContext>().Counters.AsNoTracking()
            .Where(c => c.Id == id).Select(c => c.Value).SingleAsync(Ct);
    }

    private async Task<ServiceProvider> BuildProviderAsync()
    {
        if (fixture.SkipReason is not null)
        {
            Assert.Skip(fixture.SkipReason);
        }

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddScoped<ICurrentUser, TestCurrentUser>();
        services.AddModuleDbContext<CatalogDbContext>(fixture.ConnectionString!, CatalogDbContext.SchemaName);
        var provider = services.BuildServiceProvider(validateScopes: true);

        await using var scope = provider.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<CatalogDbContext>().Database.EnsureCreatedAsync(Ct);
        return provider;
    }

    /// <summary>Holds every task until all <c>count</c> are ready, then releases them together.</summary>
    private sealed class Gate(int count)
    {
        private readonly TaskCompletionSource _open = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _waiting;

        public Task WaitAsync()
        {
            if (Interlocked.Increment(ref _waiting) >= count)
            {
                _open.TrySetResult();
            }

            return _open.Task;
        }
    }
}
