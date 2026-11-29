namespace SouqSharm.SharedKernel.Abstractions;

/// <summary>
/// A module's unit of work (implemented by its ModuleDbContext).
/// Most commands need only <see cref="SaveChangesAsync"/> (one SaveChanges is already atomic).
/// Use <see cref="ExecuteInTransactionAsync{TResult}"/> when several saves must commit together,
/// or a read-then-write must not race (Serializable). Adapted from NexusCore's IUnitOfWork/TransactionBehavior.
/// </summary>
public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Runs <paramref name="operation"/> in one database transaction inside the provider's execution strategy (retry-safe).
    /// A nested call joins the open transaction. If the operation returns a failed <c>Result</c> or throws,
    /// everything is rolled back; post-commit actions (and domain events) run only after a real commit.
    /// </summary>
    Task<TResult> ExecuteInTransactionAsync<TResult>(
        Func<CancellationToken, Task<TResult>> operation,
        TransactionIsolation isolation = TransactionIsolation.ReadCommitted,
        CancellationToken cancellationToken = default);

    /// <summary>Queues a side effect to run once, right after the outermost transaction commits (never on rollback).</summary>
    void EnqueuePostCommitAction(Func<CancellationToken, Task> action);
}

public enum TransactionIsolation
{
    ReadCommitted = 0,
    RepeatableRead = 1,

    /// <summary>For read-then-write sequences that must not race (balances, stock, bookings).</summary>
    Serializable = 2,
}
