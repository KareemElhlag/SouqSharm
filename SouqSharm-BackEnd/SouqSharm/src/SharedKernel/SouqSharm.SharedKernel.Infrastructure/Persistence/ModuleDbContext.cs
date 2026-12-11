using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Errors;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.SharedKernel.Infrastructure.Persistence;

/// <summary>
/// Base class for every module's DbContext: its own PostgreSQL schema, entity configurations picked up from the module
/// assembly, shared conventions (row versions, value objects), soft-delete filters applied last, and the module's
/// <see cref="IUnitOfWork"/>: transactions with bounded retries, row locks, advisory locks and atomic updates.
/// Concurrency guide: docs/build/12-concurrency-and-transactions.md.
/// </summary>
public abstract partial class ModuleDbContext(DbContextOptions options) : DbContext(options), IUnitOfWork
{
    /// <summary>Lock wait used when the caller does not pass one: short, so a held lock never blocks a request for long.</summary>
    public static readonly TimeSpan DefaultLockTimeout = TimeSpan.FromSeconds(2);

    private static readonly TransactionOptions DefaultOptions = new();
    private static readonly ConcurrentDictionary<IEntityType, (string Sql, IProperty Key)> LockStatements = new();
    private readonly List<Func<CancellationToken, Task>> _postCommitActions = [];
    private IDbContextTransaction? _currentTransaction;
    private TransactionIsolation _currentIsolation;

    /// <summary>True while <see cref="ExecuteInTransactionAsync{TResult}(Func{CancellationToken, Task{TResult}}, TransactionOptions?, CancellationToken)"/> is running.</summary>
    public bool HasActiveTransaction => _currentTransaction is not null;

    /// <summary>Database schema owned by the module, e.g. "marketplace". No other module writes to it.</summary>
    protected abstract string Schema { get; }

    public Task<TResult> ExecuteInTransactionAsync<TResult>(
        Func<CancellationToken, Task<TResult>> operation,
        TransactionIsolation isolation,
        CancellationToken cancellationToken = default) =>
        ExecuteInTransactionAsync(operation, new TransactionOptions { Isolation = isolation }, cancellationToken);

    public async Task<TResult> ExecuteInTransactionAsync<TResult>(
        Func<CancellationToken, Task<TResult>> operation,
        TransactionOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(operation);
        options ??= DefaultOptions;

        // Nested call: join the outer transaction (the outer options apply). Isolation cannot be raised once it is open.
        if (_currentTransaction is not null)
        {
            if (options.Isolation > _currentIsolation)
            {
                throw new InvalidOperationException(
                    $"Cannot raise isolation from {_currentIsolation} to {options.Isolation} inside an open transaction; start the outer transaction with {options.Isolation}.");
            }

            return await operation(cancellationToken).ConfigureAwait(false);
        }

        var maxRetries = Math.Max(0, options.MaxRetries ?? Settings.MaxRetries);
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                var (value, committed) = await RunOnceAsync(operation, options, cancellationToken).ConfigureAwait(false);
                if (committed)
                {
                    await RunPostCommitActionsAsync(cancellationToken).ConfigureAwait(false);
                }
                else
                {
                    _postCommitActions.Clear();
                }

                return value;
            }
            catch (Exception exception) when (Classify(exception) is not Failure.None)
            {
                _postCommitActions.Clear();
                var failure = Classify(exception);
                if (failure == Failure.Conflict && options.RetryOnConflict && attempt < maxRetries)
                {
                    // Jittered backoff: parallel losers do not collide again on the same tick.
                    await Task.Delay(TimeSpan.FromMilliseconds(Random.Shared.Next(10, 60) * (attempt + 1)), cancellationToken).ConfigureAwait(false);
                    continue;
                }

                var error = failure switch
                {
                    Failure.Unique => FindUniqueError(((UniqueConstraintException)exception).ConstraintName) ?? new Error(SharedKernelErrorCodes.General.Duplicate),
                    Failure.LockTimeout => new Error(SharedKernelErrorCodes.General.Busy),
                    _ => options.ConflictError ?? new Error(SharedKernelErrorCodes.General.Conflict),
                };

                if (ResultFailure.TryCreate(error, out TResult failed))
                {
                    return failed;
                }

                throw failure == Failure.Conflict && exception is not ConcurrencyConflictException
                    ? new ConcurrencyConflictException("The data was changed by another request.", exception)
                    : exception;
            }
        }
    }

    public void EnqueuePostCommitAction(Func<CancellationToken, Task> action)
    {
        ArgumentNullException.ThrowIfNull(action);

        if (!TryEnqueuePostCommitAction(action))
        {
            throw new InvalidOperationException("No transaction is open: run the side effect directly after SaveChangesAsync.");
        }
    }

    public bool TryEnqueuePostCommitAction(Func<CancellationToken, Task> action)
    {
        ArgumentNullException.ThrowIfNull(action);

        if (_currentTransaction is not null)
        {
            _postCommitActions.Add(action);
            return true;
        }

        // Joined another module's transaction (IJoinsAmbientTransaction): the owner runs it after that commit,
        // so the side effect never fires for rows a rollback is about to erase.
        if (this is IJoinsAmbientTransaction
            && TryGetAppService<AmbientTransaction>() is { Transaction: not null } ambient
            && !ReferenceEquals(ambient.Owner, this))
        {
            ambient.EnqueuePostCommitAction(action);
            return true;
        }

        return false;
    }
}
