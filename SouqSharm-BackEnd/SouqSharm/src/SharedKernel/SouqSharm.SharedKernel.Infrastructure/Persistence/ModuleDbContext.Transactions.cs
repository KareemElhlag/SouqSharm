using System.Data;
using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.SharedKernel.Infrastructure.Persistence;

public abstract partial class ModuleDbContext
{
    private PersistenceSettings Settings => TryGetAppService<PersistenceSettings>() ?? PersistenceSettings.Default;

    private async Task<(TResult Value, bool Committed)> RunOnceAsync<TResult>(
        Func<CancellationToken, Task<TResult>> operation,
        TransactionOptions options,
        CancellationToken cancellationToken)
    {
        var committed = false;
        var strategy = Database.CreateExecutionStrategy();

        // The execution strategy re-runs this delegate on transient errors, serialization failures and deadlocks.
        var result = await strategy.ExecuteAsync(
            async ct =>
            {
                committed = false;
                _postCommitActions.Clear();

                await using var transaction = await Database.BeginTransactionAsync(ToIsolationLevel(options.Isolation), ct).ConfigureAwait(false);
                _currentTransaction = transaction;
                _currentIsolation = options.Isolation;

                // Contexts that join ambient transactions (the notification engine) save inside this one.
                var ambient = TryGetAppService<AmbientTransaction>();
                var ownsAmbient = ambient?.TryOpen(this, transaction.GetDbTransaction()) ?? false;

                try
                {
                    var value = await operation(ct).ConfigureAwait(false);
                    if (value is Result { IsFailure: true } && options.RollbackOnFailure)
                    {
                        await transaction.RollbackAsync(ct).ConfigureAwait(false);
                        ChangeTracker.Clear();
                        if (ownsAmbient)
                        {
                            ambient!.RolledBack();
                        }

                        return value;
                    }

                    await transaction.CommitAsync(ct).ConfigureAwait(false);
                    committed = true;
                    return value;
                }
                catch
                {
                    await TryRollbackAsync(transaction).ConfigureAwait(false);
                    ChangeTracker.Clear();
                    if (ownsAmbient)
                    {
                        ambient!.RolledBack();
                    }

                    throw;
                }
                finally
                {
                    _currentTransaction = null;
                    if (ownsAmbient)
                    {
                        // Participants' post-commit actions run with this context's own — after the commit
                        // above, and only then; a rollback (committed == false) drops them with the rows.
                        var participantActions = ambient!.Close(this);
                        if (committed)
                        {
                            _postCommitActions.AddRange(participantActions);
                        }
                    }
                }
            },
            cancellationToken).ConfigureAwait(false);

        return (result, committed);
    }

    /// <summary>
    /// Rolls back after a failure without hiding it: when the failure was the commit itself (e.g. a serialization failure),
    /// the transaction is already completed and a second rollback would throw instead of the real error.
    /// </summary>
    private static async Task TryRollbackAsync(IDbContextTransaction transaction)
    {
        try
        {
            await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
        }
        catch (InvalidOperationException)
        {
            // Already completed by the failed commit: nothing to roll back.
        }
        catch (NpgsqlException)
        {
            // The connection broke: the server rolls the transaction back on its own.
        }
    }

    private Error? FindUniqueError(string constraintName) =>
        string.IsNullOrEmpty(constraintName) ? null : TryGetAppService<IUniqueConstraintErrors>()?.Find(constraintName);

    private TService? TryGetAppService<TService>()
        where TService : class
    {
        try
        {
            return this.GetService<TService>();
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    private static Failure Classify(Exception exception) => exception switch
    {
        ConcurrencyConflictException => Failure.Conflict,
        UniqueConstraintException => Failure.Unique,
        LockTimeoutException => Failure.LockTimeout,
        RetryLimitExceededException retry when IsRaceLoss(retry.InnerException) => Failure.Conflict,
        PostgresException or DbUpdateException when IsRaceLoss(exception) => Failure.Conflict,
        _ => Failure.None,
    };

    private static bool IsRaceLoss(Exception? exception) => exception switch
    {
        PostgresException postgres => postgres.SqlState is PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.DeadlockDetected,
        DbUpdateException update => IsRaceLoss(update.InnerException),
        _ => false,
    };

    private async Task RunPostCommitActionsAsync(CancellationToken cancellationToken)
    {
        var actions = _postCommitActions.ToArray();
        _postCommitActions.Clear();

        foreach (var action in actions)
        {
            await action(cancellationToken).ConfigureAwait(false);
        }
    }

    private static IsolationLevel ToIsolationLevel(TransactionIsolation isolation) => isolation switch
    {
        TransactionIsolation.RepeatableRead => IsolationLevel.RepeatableRead,
        TransactionIsolation.Serializable => IsolationLevel.Serializable,
        _ => IsolationLevel.ReadCommitted,
    };

    private enum Failure
    {
        None,
        Conflict,
        Unique,
        LockTimeout,
    }

    /// <summary>Builds a failed <c>Result</c> / <c>Result&lt;T&gt;</c> for a generic TResult.</summary>
    private static class ResultFailure
    {
        private static readonly MethodInfo GenericFailure = typeof(Result).GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Single(method => method.Name == nameof(Result.Failure) && method.IsGenericMethodDefinition);

        public static bool TryCreate<TResult>(Error error, out TResult result)
        {
            var type = typeof(TResult);
            if (type == typeof(Result))
            {
                result = (TResult)(object)Result.Failure(error);
                return true;
            }

            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Result<>))
            {
                result = (TResult)GenericFailure.MakeGenericMethod(type.GetGenericArguments()[0]).Invoke(null, [error])!;
                return true;
            }

            result = default!;
            return false;
        }
    }
}
