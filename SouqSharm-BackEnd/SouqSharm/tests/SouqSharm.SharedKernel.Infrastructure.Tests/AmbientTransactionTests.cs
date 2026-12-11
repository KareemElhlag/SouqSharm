using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Errors;
using SouqSharm.SharedKernel.Infrastructure.Persistence;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.SharedKernel.Infrastructure.Tests;

/// <summary>A context that joins ambient transactions (like the notification engine), in its own schema.</summary>
internal sealed class InboxDbContext(DbContextOptions<InboxDbContext> options) : ModuleDbContext(options), IJoinsAmbientTransaction
{
    public const string SchemaName = "inbox_test";

    public DbSet<Counter> Messages => Set<Counter>();

    protected override string Schema => SchemaName;

    protected override void ConfigureModel(ModelBuilder modelBuilder) =>
        modelBuilder.Entity<Counter>(message =>
        {
            message.HasKey(c => c.Id);
            message.Ignore(c => c.DomainEvents);
        });
}

/// <summary>
/// The shared transaction (S2) on real PostgreSQL: a joining context saves inside the transaction another module has
/// open, so both commit or roll back together; outside one it saves on its own.
/// </summary>
public sealed class AmbientTransactionTests(PostgresFixture fixture) : IClassFixture<PostgresFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task JoiningContext_CommitsWithTheModuleTransaction()
    {
        await using var provider = await BuildProviderAsync();
        var messageId = Guid.NewGuid();

        await using (var scope = provider.CreateAsyncScope())
        {
            var catalog = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
            var inbox = scope.ServiceProvider.GetRequiredService<InboxDbContext>();

            var result = await ((IUnitOfWork)catalog).ExecuteInTransactionAsync(async ct =>
            {
                catalog.Products.Add(new Product(Guid.NewGuid(), "ambient-commit"));
                await catalog.SaveChangesAsync(ct);
                inbox.Messages.Add(new Counter(messageId));
                await inbox.SaveChangesAsync(ct);
                return Result.Success();
            }, cancellationToken: Ct);

            Assert.True(result.IsSuccess);
        }

        Assert.Equal((1, true), (await ProductsAsync(provider, "ambient-commit"), await MessageExistsAsync(provider, messageId)));
    }

    [Fact]
    public async Task JoiningContext_RollsBackWithTheModuleTransaction_AndForgetsWhatItSaved()
    {
        await using var provider = await BuildProviderAsync();
        var messageId = Guid.NewGuid();

        await using (var scope = provider.CreateAsyncScope())
        {
            var catalog = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
            var inbox = scope.ServiceProvider.GetRequiredService<InboxDbContext>();

            var result = await ((IUnitOfWork)catalog).ExecuteInTransactionAsync(async ct =>
            {
                catalog.Products.Add(new Product(Guid.NewGuid(), "ambient-rollback"));
                await catalog.SaveChangesAsync(ct);
                inbox.Messages.Add(new Counter(messageId));
                await inbox.SaveChangesAsync(ct);
                return Result.Failure(new Error(SharedKernelErrorCodes.General.Unexpected));
            }, cancellationToken: Ct);

            Assert.True(result.IsFailure);
            Assert.Empty(inbox.ChangeTracker.Entries());
        }

        Assert.Equal((0, false), (await ProductsAsync(provider, "ambient-rollback"), await MessageExistsAsync(provider, messageId)));
    }

    [Fact]
    public async Task JoiningContext_OutsideATransaction_SavesOnItsOwn_AndKeepsWorkingAfterJoining()
    {
        await using var provider = await BuildProviderAsync();
        var alone = Guid.NewGuid();
        var after = Guid.NewGuid();

        await using (var scope = provider.CreateAsyncScope())
        {
            var catalog = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
            var inbox = scope.ServiceProvider.GetRequiredService<InboxDbContext>();

            inbox.Messages.Add(new Counter(alone));
            await inbox.SaveChangesAsync(Ct);

            await ((IUnitOfWork)catalog).ExecuteInTransactionAsync(async ct =>
            {
                inbox.Messages.Add(new Counter(Guid.NewGuid()));
                await inbox.SaveChangesAsync(ct);
                return Result.Success();
            }, cancellationToken: Ct);

            // Back on its own connection: its own transaction works as before.
            await ((IUnitOfWork)inbox).ExecuteInTransactionAsync(async ct =>
            {
                inbox.Messages.Add(new Counter(after));
                await inbox.SaveChangesAsync(ct);
                return Result.Success();
            }, cancellationToken: Ct);
        }

        Assert.True(await MessageExistsAsync(provider, alone));
        Assert.True(await MessageExistsAsync(provider, after));
    }

    [Fact]
    public async Task ParticipantPostCommitAction_RunsAfterTheOwnerCommits_AndIsDroppedOnRollback()
    {
        // What the realtime push relies on (ADR-0015): a joining context queues a side effect for after the
        // owner's commit, so it never fires for rows a rollback erases.
        await using var provider = await BuildProviderAsync();
        var log = new List<string>();

        await using (var scope = provider.CreateAsyncScope())
        {
            var catalog = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
            var inbox = scope.ServiceProvider.GetRequiredService<InboxDbContext>();

            // Outside any transaction there is nothing to wait for: the caller runs it itself.
            Assert.False(((IUnitOfWork)inbox).TryEnqueuePostCommitAction(_ => Task.CompletedTask));

            var committed = await ((IUnitOfWork)catalog).ExecuteInTransactionAsync(async ct =>
            {
                inbox.Messages.Add(new Counter(Guid.NewGuid()));
                await inbox.SaveChangesAsync(ct);
                Assert.True(((IUnitOfWork)inbox).TryEnqueuePostCommitAction(
                    _ => { log.Add("after-commit"); return Task.CompletedTask; }));
                Assert.Empty(log);
                return Result.Success();
            }, cancellationToken: Ct);
            Assert.True(committed.IsSuccess);
            Assert.Equal(["after-commit"], log);

            var rolledBack = await ((IUnitOfWork)catalog).ExecuteInTransactionAsync(async ct =>
            {
                inbox.Messages.Add(new Counter(Guid.NewGuid()));
                await inbox.SaveChangesAsync(ct);
                Assert.True(((IUnitOfWork)inbox).TryEnqueuePostCommitAction(
                    _ => { log.Add("after-rollback"); return Task.CompletedTask; }));
                return Result.Failure(new Error(SharedKernelErrorCodes.General.Unexpected));
            }, cancellationToken: Ct);
            Assert.True(rolledBack.IsFailure);
            Assert.Equal(["after-commit"], log);
        }
    }

    private static async Task<int> ProductsAsync(ServiceProvider provider, string name)
    {
        await using var scope = provider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<CatalogDbContext>().Products.CountAsync(p => p.Name == name, Ct);
    }

    private static async Task<bool> MessageExistsAsync(ServiceProvider provider, Guid id)
    {
        await using var scope = provider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<InboxDbContext>().Messages.AnyAsync(m => m.Id == id, Ct);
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
        services.AddModuleDbContext<InboxDbContext>(fixture.ConnectionString!, InboxDbContext.SchemaName);
        var provider = services.BuildServiceProvider(validateScopes: true);

        await using var scope = provider.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<CatalogDbContext>().Database.EnsureCreatedAsync(Ct);
        try
        {
            // EnsureCreated skips a database that already has tables: create the inbox schema's tables directly.
            await scope.ServiceProvider.GetRequiredService<InboxDbContext>().GetService<IRelationalDatabaseCreator>().CreateTablesAsync(Ct);
        }
        catch (PostgresException exception) when (exception.SqlState is PostgresErrorCodes.DuplicateTable or PostgresErrorCodes.DuplicateSchema)
        {
            // Another test of this class created them already.
        }

        return provider;
    }
}
