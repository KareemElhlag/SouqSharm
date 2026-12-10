using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Errors;
using SouqSharm.SharedKernel.Infrastructure.Messaging;
using SouqSharm.SharedKernel.Infrastructure.Persistence;
using SouqSharm.SharedKernel.Messaging;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.SharedKernel.Infrastructure.Tests;

/// <summary>The test assembly's single module unit of work, discovered by AddHandlersFromAssembly.</summary>
internal interface ITransactionalTestUnitOfWork : IUnitOfWork;

public enum TransactionalOutcome
{
    Success,
    Failure,
    Throw,
    NestedThenFailure,
}

public sealed record TransactionalWriteCommand(string Name, TransactionalOutcome Outcome)
    : ICommand, ITransactionalCommand;

internal sealed class TransactionalWriteHandler(CatalogDbContext db, ITransactionalTestUnitOfWork unitOfWork)
    : ICommandHandler<TransactionalWriteCommand>
{
    public async Task<Result> HandleAsync(TransactionalWriteCommand command, CancellationToken cancellationToken)
    {
        db.Products.Add(new Product(Guid.NewGuid(), command.Name + "-1"));
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        if (command.Outcome == TransactionalOutcome.NestedThenFailure)
        {
            // An explicit transaction inside a marked handler joins the behavior's transaction.
            var inner = await unitOfWork.ExecuteInTransactionAsync(async ct =>
            {
                db.Products.Add(new Product(Guid.NewGuid(), command.Name + "-2"));
                await db.SaveChangesAsync(ct).ConfigureAwait(false);
                return Result.Success();
            }, cancellationToken: cancellationToken).ConfigureAwait(false);
            Assert.True(inner.IsSuccess);
            Assert.True(db.HasActiveTransaction);
            return Result.Failure(new Error(SharedKernelErrorCodes.General.Unexpected));
        }

        db.Products.Add(new Product(Guid.NewGuid(), command.Name + "-2"));
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return command.Outcome switch
        {
            TransactionalOutcome.Success => Result.Success(),
            TransactionalOutcome.Failure => Result.Failure(new Error(SharedKernelErrorCodes.General.Unexpected)),
            _ => throw new InvalidOperationException("boom"),
        };
    }
}

public sealed record PlainWriteCommand(string Name) : ICommand;

internal sealed class PlainWriteHandler(CatalogDbContext db) : ICommandHandler<PlainWriteCommand>
{
    public async Task<Result> HandleAsync(PlainWriteCommand command, CancellationToken cancellationToken)
    {
        db.Products.Add(new Product(Guid.NewGuid(), command.Name + "-1"));
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Failure(new Error(SharedKernelErrorCodes.General.Unexpected));
    }
}

public sealed record TransactionProbeCommand : ICommand<bool>, ITransactionalCommand;

internal sealed class TransactionProbeHandler(CatalogDbContext db) : ICommandHandler<TransactionProbeCommand, bool>
{
    public Task<Result<bool>> HandleAsync(TransactionProbeCommand command, CancellationToken cancellationToken) =>
        Task.FromResult(Result.Success(db.HasActiveTransaction));
}

public sealed record TransactionProbeQuery : IQuery<bool>;

internal sealed class TransactionProbeQueryHandler(CatalogDbContext db) : IQueryHandler<TransactionProbeQuery, bool>
{
    public Task<Result<bool>> HandleAsync(TransactionProbeQuery query, CancellationToken cancellationToken) =>
        Task.FromResult(Result.Success(db.HasActiveTransaction));
}

/// <summary>
/// The Transaction behavior on real PostgreSQL: a marked command commits on success and rolls back every
/// save on a failed Result or an exception; queries and unmarked commands open no transaction.
/// </summary>
public sealed class TransactionBehaviorTests(PostgresFixture fixture) : IClassFixture<PostgresFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task MarkedCommand_Success_CommitsEverySave()
    {
        await using var provider = await BuildProviderAsync();
        await using var scope = provider.CreateAsyncScope();
        var handler = scope.ServiceProvider.GetRequiredService<ICommandHandler<TransactionalWriteCommand>>();

        Assert.StartsWith("LoggingCommandHandler", handler.GetType().Name, StringComparison.Ordinal);
        var result = await handler.HandleAsync(
            new TransactionalWriteCommand("txb-commit", TransactionalOutcome.Success), Ct);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, await CountAsync(provider, "txb-commit-"));
    }

    [Fact]
    public async Task MarkedCommand_FailedResult_RollsBackEverySave()
    {
        await using var provider = await BuildProviderAsync();
        await using var scope = provider.CreateAsyncScope();
        var handler = scope.ServiceProvider.GetRequiredService<ICommandHandler<TransactionalWriteCommand>>();

        var result = await handler.HandleAsync(
            new TransactionalWriteCommand("txb-fail", TransactionalOutcome.Failure), Ct);

        Assert.True(result.IsFailure);
        Assert.Equal(0, await CountAsync(provider, "txb-fail-"));
    }

    [Fact]
    public async Task MarkedCommand_Exception_RollsBackAndRethrows()
    {
        await using var provider = await BuildProviderAsync();
        await using var scope = provider.CreateAsyncScope();
        var handler = scope.ServiceProvider.GetRequiredService<ICommandHandler<TransactionalWriteCommand>>();

        await Assert.ThrowsAsync<InvalidOperationException>(() => handler.HandleAsync(
            new TransactionalWriteCommand("txb-throw", TransactionalOutcome.Throw), Ct));

        Assert.Equal(0, await CountAsync(provider, "txb-throw-"));
    }

    [Fact]
    public async Task MarkedCommand_ExplicitNestedTransaction_JoinsAndRollsBackWithOuter()
    {
        await using var provider = await BuildProviderAsync();
        await using var scope = provider.CreateAsyncScope();
        var handler = scope.ServiceProvider.GetRequiredService<ICommandHandler<TransactionalWriteCommand>>();

        var result = await handler.HandleAsync(
            new TransactionalWriteCommand("txb-nested", TransactionalOutcome.NestedThenFailure), Ct);

        Assert.True(result.IsFailure);
        Assert.Equal(0, await CountAsync(provider, "txb-nested-"));
    }

    [Fact]
    public async Task OnlyMarkedCommands_OpenATransaction()
    {
        await using var provider = await BuildProviderAsync();
        await using var scope = provider.CreateAsyncScope();

        var probe = scope.ServiceProvider.GetRequiredService<ICommandHandler<TransactionProbeCommand, bool>>();
        var query = scope.ServiceProvider.GetRequiredService<IQueryHandler<TransactionProbeQuery, bool>>();
        var plain = scope.ServiceProvider.GetRequiredService<ICommandHandler<PlainWriteCommand>>();

        Assert.True((await probe.HandleAsync(new TransactionProbeCommand(), Ct)).Value);
        Assert.False((await query.HandleAsync(new TransactionProbeQuery(), Ct)).Value);

        // Unmarked: the save already committed before the failure result, so the row stays. This is the
        // documented boundary of the opt-in behavior, not a bug.
        var result = await plain.HandleAsync(new PlainWriteCommand("txb-plain"), Ct);
        Assert.True(result.IsFailure);
        Assert.Equal(1, await CountAsync(provider, "txb-plain-"));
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

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddScoped<ICurrentUser, TestCurrentUser>();
        services.AddModuleDbContext<CatalogDbContext>(fixture.ConnectionString!, CatalogDbContext.SchemaName);
        services.AddScoped<ITransactionalTestUnitOfWork, TransactionalTestUnitOfWork>();
        services.AddHandlersFromAssembly(typeof(TransactionBehaviorTests).Assembly);
        var provider = services.BuildServiceProvider(validateScopes: true);

        await using var scope = provider.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<CatalogDbContext>().Database.EnsureCreatedAsync(Ct);
        return provider;
    }
}

/// <summary>Delegates to the test DbContext, mirroring how a module registers its DbContext as its unit of work.</summary>
internal sealed class TransactionalTestUnitOfWork(CatalogDbContext db) : ITransactionalTestUnitOfWork
{
    private IUnitOfWork Inner => db;

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) =>
        Inner.SaveChangesAsync(cancellationToken);

    public Task<TResult> ExecuteInTransactionAsync<TResult>(
        Func<CancellationToken, Task<TResult>> operation,
        TransactionOptions? options = null,
        CancellationToken cancellationToken = default) =>
        Inner.ExecuteInTransactionAsync(operation, options, cancellationToken);

    public void EnqueuePostCommitAction(Func<CancellationToken, Task> action) =>
        Inner.EnqueuePostCommitAction(action);

    public Task LockForUpdateAsync<TEntity>(
        TEntity entity,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default)
        where TEntity : class =>
        Inner.LockForUpdateAsync(entity, timeout, cancellationToken);

    public Task AcquireAdvisoryLockAsync(
        string key,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default) =>
        Inner.AcquireAdvisoryLockAsync(key, timeout, cancellationToken);

    public Task ReloadAsync<TEntity>(TEntity entity, CancellationToken cancellationToken = default)
        where TEntity : class =>
        Inner.ReloadAsync(entity, cancellationToken);
}
