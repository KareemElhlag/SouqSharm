using SouqSharm.SharedKernel.Results;

namespace SouqSharm.SharedKernel.Abstractions;

/// <summary>
/// A module's unit of work (implemented by its ModuleDbContext).
/// Most commands need only <see cref="SaveChangesAsync"/> (one SaveChanges is already atomic; a stale row version fails
/// with <see cref="ConcurrencyConflictException"/>). Use <see cref="ExecuteInTransactionAsync{TResult}(Func{CancellationToken, Task{TResult}}, TransactionOptions?, CancellationToken)"/>
/// when several saves must commit together, when a conflict should be retried, or with the locks below.
/// Which tool when: docs/build/12-concurrency-and-transactions.md.
/// </summary>
public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Runs <paramref name="operation"/> in one database transaction. A nested call joins the open transaction (its options
    /// are ignored). The operation can run more than once: on a concurrency conflict (row version), a serialization failure,
    /// a deadlock or a transient connection error it is retried up to <see cref="TransactionOptions.MaxRetries"/> times with
    /// a fresh change tracker, so it must load what it changes inside the delegate and must not do side effects other than
    /// database writes; use <see cref="EnqueuePostCommitAction"/> for those (they run once, after the final commit).
    /// <para>
    /// When <typeparamref name="TResult"/> is a <c>Result</c>, concurrency and database-rule failures come back as a failed
    /// result (GEN.Conflict or <see cref="TransactionOptions.ConflictError"/>, GEN.Duplicate or the module's mapped error,
    /// GEN.Busy for a lock timeout); otherwise they are thrown as the provider-free exceptions in this namespace.
    /// </para>
    /// </summary>
    Task<TResult> ExecuteInTransactionAsync<TResult>(
        Func<CancellationToken, Task<TResult>> operation,
        TransactionOptions? options = null,
        CancellationToken cancellationToken = default);

    /// <summary>Same as the overload with options, with only the isolation level set.</summary>
    Task<TResult> ExecuteInTransactionAsync<TResult>(
        Func<CancellationToken, Task<TResult>> operation,
        TransactionIsolation isolation,
        CancellationToken cancellationToken = default) =>
        ExecuteInTransactionAsync(operation, new TransactionOptions { Isolation = isolation }, cancellationToken);

    /// <summary>Queues a side effect to run once, right after the outermost transaction commits (never on rollback).</summary>
    void EnqueuePostCommitAction(Func<CancellationToken, Task> action);

    /// <summary>
    /// Like <see cref="EnqueuePostCommitAction"/>, but answers instead of throwing when no transaction is open:
    /// true = queued, it runs after the commit (this unit of work's own transaction, or the ambient transaction
    /// another module opened and this one joined); false = nothing is open, so what was just saved is already
    /// committed and the caller runs the side effect itself, right away.
    /// </summary>
    bool TryEnqueuePostCommitAction(Func<CancellationToken, Task> action) => false;

    /// <summary>
    /// Pessimistic row lock (<c>SELECT … FOR UPDATE</c>) on <paramref name="entity"/>'s row, then reloads the entity so the
    /// caller works on the values that are current under the lock. Only inside <see cref="ExecuteInTransactionAsync{TResult}(Func{CancellationToken, Task{TResult}}, TransactionOptions?, CancellationToken)"/>;
    /// the lock is held until the transaction ends. Waiting longer than <paramref name="timeout"/> (default 2 s) fails with
    /// <see cref="LockTimeoutException"/> (GEN.Busy). Do slow work (password hashing, HTTP calls) before taking the lock.
    /// </summary>
    Task LockForUpdateAsync<TEntity>(TEntity entity, TimeSpan? timeout = null, CancellationToken cancellationToken = default)
        where TEntity : class;

    /// <summary>
    /// Transaction-scoped advisory lock on a string key (e.g. "identity:otp-send:password-reset:a@b.com"): every caller with
    /// the same key runs one at a time until its transaction ends. Same rules and timeout as <see cref="LockForUpdateAsync{TEntity}"/>.
    /// Use it to make a check-then-insert atomic when there is no single row to lock.
    /// </summary>
    Task AcquireAdvisoryLockAsync(string key, TimeSpan? timeout = null, CancellationToken cancellationToken = default);

    /// <summary>Loads the current database values into a tracked (or detached) entity, e.g. at the start of a retried operation.</summary>
    Task ReloadAsync<TEntity>(TEntity entity, CancellationToken cancellationToken = default)
        where TEntity : class;
}

/// <summary>How <see cref="IUnitOfWork.ExecuteInTransactionAsync{TResult}(Func{CancellationToken, Task{TResult}}, TransactionOptions?, CancellationToken)"/> runs.</summary>
public sealed record TransactionOptions
{
    /// <summary>Read Committed by default; Serializable for read-then-write sequences that no lock covers.</summary>
    public TransactionIsolation Isolation { get; init; } = TransactionIsolation.ReadCommitted;

    /// <summary>Extra attempts after a conflict or transient failure. Null = the configured default (Persistence:MaxRetries, 3).</summary>
    public int? MaxRetries { get; init; }

    /// <summary>False: a row-version conflict is not retried and comes back at once as the conflict error.</summary>
    public bool RetryOnConflict { get; init; } = true;

    /// <summary>The error returned when a conflict is final (not retried, or retries used up). Null = GEN.Conflict.</summary>
    public Error? ConflictError { get; init; }

    /// <summary>
    /// True (default): a failed <c>Result</c> rolls everything back. False: what the operation saved is committed even when it
    /// returns a failure (e.g. counting a wrong one-time code while still answering "invalid"). Exceptions always roll back.
    /// </summary>
    public bool RollbackOnFailure { get; init; } = true;
}

public enum TransactionIsolation
{
    ReadCommitted = 0,
    RepeatableRead = 1,

    /// <summary>For read-then-write sequences that must not race (balances, stock, bookings).</summary>
    Serializable = 2,
}
