using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Errors;
using SouqSharm.SharedKernel.Infrastructure.Events;
using SouqSharm.SharedKernel.Infrastructure.Persistence;
using SouqSharm.SharedKernel.Infrastructure.Settings;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.SharedKernel.Infrastructure.Tests;

/// <summary>ModuleDbContext.ExecuteInTransactionAsync on real PostgreSQL: commit, rollback, nesting, post-commit and events.</summary>
public sealed class TransactionTests(PostgresFixture fixture) : IClassFixture<PostgresFixture>
{
    private static readonly Error Rejected = new(SharedKernelErrorCodes.General.Unexpected);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Commit_SavesEverything_ThenRunsPostCommitActionsAndEvents()
    {
        await using var provider = await BuildProviderAsync();
        var handler = provider.GetRequiredService<RecordingHandler>();
        var log = new List<string>();

        await using (var scope = provider.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
            IUnitOfWork uow = db;

            var result = await uow.ExecuteInTransactionAsync(async ct =>
            {
                var product = new Product(Guid.NewGuid(), "tx-commit-1");
                product.Publish(DateTimeOffset.UtcNow);
                db.Products.Add(product);
                await db.SaveChangesAsync(ct);

                db.Products.Add(new Product(Guid.NewGuid(), "tx-commit-2"));
                await db.SaveChangesAsync(ct);

                uow.EnqueuePostCommitAction(_ => { log.Add("after-commit"); return Task.CompletedTask; });

                // Saved but not committed: no event yet, no side effect yet.
                Assert.Empty(handler.Received);
                Assert.Empty(log);
                return Result.Success();
            }, cancellationToken: Ct);

            Assert.True(result.IsSuccess);
        }

        Assert.Equal(["after-commit"], log);

        // The event was stored in the transaction, not dispatched from memory; the dispatcher delivers it now.
        Assert.Empty(handler.Received);
        await using (var scope = provider.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<DomainEventOutboxDispatcher>().DispatchOnceAsync(Ct);
        }

        Assert.Single(handler.Received);
        Assert.Equal(2, await CountAsync(provider, "tx-commit-"));
    }

    [Fact]
    public async Task FailedResult_RollsBack_AndSkipsSideEffects()
    {
        await using var provider = await BuildProviderAsync();
        var handler = provider.GetRequiredService<RecordingHandler>();
        var ran = false;

        await using (var scope = provider.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
            var result = await db.ExecuteInTransactionAsync(async ct =>
            {
                var product = new Product(Guid.NewGuid(), "tx-fail-1");
                product.Publish(DateTimeOffset.UtcNow);
                db.Products.Add(product);
                await db.SaveChangesAsync(ct);
                db.EnqueuePostCommitAction(_ => { ran = true; return Task.CompletedTask; });
                return Result.Failure(Rejected);
            }, cancellationToken: Ct);

            Assert.True(result.IsFailure);
            Assert.False(db.HasActiveTransaction);
            Assert.Empty(db.ChangeTracker.Entries());
        }

        Assert.False(ran);
        Assert.Empty(handler.Received);
        Assert.Equal(0, await CountAsync(provider, "tx-fail-"));

        // The rolled-back event left no pending outbox row behind.
        await using (var scope = provider.CreateAsyncScope())
        {
            var claimed = await scope.ServiceProvider.GetRequiredService<DomainEventOutboxDispatcher>().DispatchOnceAsync(Ct);
            Assert.Equal(0, claimed);
        }

        Assert.Empty(handler.Received);
    }

    [Fact]
    public async Task Exception_RollsBack_AndRethrows()
    {
        await using var provider = await BuildProviderAsync();

        await using (var scope = provider.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
            await Assert.ThrowsAsync<InvalidOperationException>(() => db.ExecuteInTransactionAsync<Result>(async ct =>
            {
                db.Products.Add(new Product(Guid.NewGuid(), "tx-throw-1"));
                await db.SaveChangesAsync(ct);
                throw new InvalidOperationException("boom");
            }, cancellationToken: Ct));
        }

        Assert.Equal(0, await CountAsync(provider, "tx-throw-"));
    }

    [Fact]
    public async Task NestedCall_JoinsOuterTransaction_AndOuterFailureUndoesBoth()
    {
        await using var provider = await BuildProviderAsync();

        await using (var scope = provider.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
            var result = await db.ExecuteInTransactionAsync(async ct =>
            {
                var inner = await db.ExecuteInTransactionAsync(async innerCt =>
                {
                    db.Products.Add(new Product(Guid.NewGuid(), "tx-nested-1"));
                    await db.SaveChangesAsync(innerCt);
                    return Result.Success();
                }, cancellationToken: ct);

                Assert.True(inner.IsSuccess);
                Assert.True(db.HasActiveTransaction);
                return Result.Failure(Rejected);
            }, cancellationToken: Ct);

            Assert.True(result.IsFailure);
        }

        Assert.Equal(0, await CountAsync(provider, "tx-nested-"));
    }

    [Fact]
    public async Task NestedCall_CannotRaiseIsolation()
    {
        await using var provider = await BuildProviderAsync();
        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();

        await Assert.ThrowsAsync<InvalidOperationException>(() => db.ExecuteInTransactionAsync(
            ct => db.ExecuteInTransactionAsync(_ => Task.FromResult(Result.Success()), TransactionIsolation.Serializable, ct),
            TransactionIsolation.ReadCommitted,
            Ct));
    }

    [Fact]
    public async Task Serializable_Commits()
    {
        await using var provider = await BuildProviderAsync();

        await using (var scope = provider.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
            var result = await db.ExecuteInTransactionAsync(async ct =>
            {
                var existing = await db.Products.CountAsync(p => p.Name.StartsWith("tx-serial-"), ct);
                db.Products.Add(new Product(Guid.NewGuid(), $"tx-serial-{existing + 1}"));
                await db.SaveChangesAsync(ct);
                return Result.Success();
            }, TransactionIsolation.Serializable, Ct);

            Assert.True(result.IsSuccess);
        }

        Assert.Equal(1, await CountAsync(provider, "tx-serial-"));
    }

    [Fact]
    public async Task EnqueuePostCommitAction_WithoutTransaction_Throws()
    {
        await using var provider = await BuildProviderAsync();
        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();

        Assert.Throws<InvalidOperationException>(() => db.EnqueuePostCommitAction(_ => Task.CompletedTask));
    }

    private static async Task<int> CountAsync(ServiceProvider provider, string prefix)
    {
        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
        return await db.Products.CountAsync(p => p.Name.StartsWith(prefix), Ct);
    }

    private async Task<ServiceProvider> BuildProviderAsync()
    {
        if (fixture.SkipReason is not null)
        {
            Assert.Skip(fixture.SkipReason);
        }

        var handler = new RecordingHandler();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddScoped<ICurrentUser, TestCurrentUser>();
        services.AddSingleton(handler);
        services.AddSingleton<IDomainEventHandler<ProductPublished>>(handler);
        services.AddModuleDbContext<CatalogDbContext>(fixture.ConnectionString!, CatalogDbContext.SchemaName);
        services.AddModuleDbContext<PlatformSettingsDbContext>(fixture.ConnectionString!, PlatformSettingsDbContext.SchemaName);
        services.AddDomainEventOutbox();
        var provider = services.BuildServiceProvider(validateScopes: true);

        await using var scope = provider.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<CatalogDbContext>().Database.EnsureCreatedAsync(Ct);
        await PostgresTests.CreatePlatformTablesAsync(scope.ServiceProvider);
        return provider;
    }
}
