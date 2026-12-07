using SouqSharm.Identity.Contracts;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Messaging;
using SouqSharm.SharedKernel.Results;
using SouqSharm.SharedServices.Contracts.Notifications;
using SouqSharm.Stores.Application.Abstractions;
using SouqSharm.Stores.Domain.Errors;
using SouqSharm.Stores.Domain.Stores;

namespace SouqSharm.Stores.Application.Stores;

/// <summary>
/// "Suspend all": the store and its owner's account, with the same reason and actor. Both change or neither does:
/// the store change is saved inside a Stores transaction, the account is suspended before that transaction commits,
/// and if the account step fails the store change rolls back. If the commit itself fails after the account was
/// suspended, the account is reactivated again (compensation, idempotent; a failed undo is logged, not thrown) — Identity
/// does not join the shared transaction (S2).
/// </summary>
internal sealed class SuspendStoreAndOwnerHandler(
    IStoreRepository stores,
    IAccountDirectory accounts,
    IAccountSuspension suspension,
    IStoresUnitOfWork unitOfWork,
    IClock clock,
    INotificationService notifications,
    IEnumerable<IOpenRequestHolds> holds,
    IStoresCompensationLog compensationLog) : ICommandHandler<SuspendStoreAndOwnerCommand>
{
    public async Task<Result> HandleAsync(SuspendStoreAndOwnerCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var store = await stores.GetByIdAsync(new StoreId(command.StoreId), cancellationToken).ConfigureAwait(false);
        if (store is null)
        {
            return StoreErrors.StoreNotFound;
        }

        var ownerId = store.Owner?.UserId;
        if (ownerId is null)
        {
            return StoreErrors.OwnerNotLinked;
        }

        var account = await accounts.FindAsync(ownerId.Value, cancellationToken).ConfigureAwait(false);
        var accountNeedsChange = account is { State: AccountState.Active };

        // In the store transaction: the store's open purchase and booking requests go on hold (Commerce and Bookables
        // join it) and the owner's notice is saved; the owner cannot sign in while suspended, it waits for the restore.
        return await AcrossModules.RunAsync(
            unitOfWork,
            change: () => store.Suspend(command.Reason, command.ActorId, clock.UtcNow),
            other: accountNeedsChange
                ? ct => suspension.SuspendAsync(ownerId.Value, command.Reason, command.ActorId, ct)
                : null,
            undoOther: ct => UndoAsync(ownerId.Value, command.ActorId, ct),
            new Compensation(compensationLog, "suspend-with-owner", command.StoreId, ownerId.Value),
            cancellationToken,
            notice: async ct =>
            {
                foreach (var requests in holds)
                {
                    await requests.HoldAsync(HoldTarget.Store(command.StoreId), command.Reason, command.ActorId, ct).ConfigureAwait(false);
                }

                await StoreNotices.SuspendedAsync(notifications, store, command.Reason, ct).ConfigureAwait(false);
            }).ConfigureAwait(false);
    }

    /// <summary>
    /// Idempotent undo: reactivates the owner only while the account is still suspended (a repeated undo, or an
    /// account reactivated by someone else meanwhile, is a no-op). The requests held in the store transaction rolled
    /// back with it; held ones are never held twice on a retry (only requests not on hold are picked).
    /// </summary>
    private async Task<Result> UndoAsync(Guid ownerId, Guid actorId, CancellationToken cancellationToken)
    {
        var now = await accounts.FindAsync(ownerId, cancellationToken).ConfigureAwait(false);
        return now is { State: AccountState.Suspended }
            ? await suspension.ReactivateAsync(ownerId, actorId, cancellationToken).ConfigureAwait(false)
            : Result.Success();
    }
}

/// <summary>"Restore all": the store back to Active and the owner's account reactivated, together.</summary>
internal sealed class RestoreStoreAndOwnerHandler(
    IStoreRepository stores,
    IAccountDirectory accounts,
    IAccountSuspension suspension,
    IStoresUnitOfWork unitOfWork,
    IClock clock,
    INotificationService notifications,
    IEnumerable<IOpenRequestHolds> holds,
    IStoresCompensationLog compensationLog) : ICommandHandler<RestoreStoreAndOwnerCommand>
{
    public async Task<Result> HandleAsync(RestoreStoreAndOwnerCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var store = await stores.GetByIdAsync(new StoreId(command.StoreId), cancellationToken).ConfigureAwait(false);
        if (store is null)
        {
            return StoreErrors.StoreNotFound;
        }

        var ownerId = store.Owner?.UserId;
        if (ownerId is null)
        {
            return StoreErrors.OwnerMissing;
        }

        var account = await accounts.FindAsync(ownerId.Value, cancellationToken).ConfigureAwait(false);
        var accountNeedsChange = account is { State: AccountState.Suspended };

        return await AcrossModules.RunAsync(
            unitOfWork,
            change: () => store.Restore(command.Note, command.ActorId, clock.UtcNow),
            other: accountNeedsChange
                ? ct => suspension.ReactivateAsync(ownerId.Value, command.ActorId, ct)
                : null,
            undoOther: ct => UndoAsync(ownerId.Value, command.ActorId, ct),
            new Compensation(compensationLog, "restore-with-owner", command.StoreId, ownerId.Value),
            cancellationToken,
            notice: async ct =>
            {
                // The store's requests on hold go back to the status they had, in the store transaction.
                await StoreRequestHolds.ReleaseAsync(holds, command.StoreId, command.ActorId, ct).ConfigureAwait(false);

                await StoreNotices.RestoredAsync(notifications, store, ct).ConfigureAwait(false);
            }).ConfigureAwait(false);
    }

    /// <summary>Idempotent undo: suspends the owner again only while the account is still active.</summary>
    private async Task<Result> UndoAsync(Guid ownerId, Guid actorId, CancellationToken cancellationToken)
    {
        var now = await accounts.FindAsync(ownerId, cancellationToken).ConfigureAwait(false);
        return now is { State: AccountState.Active }
            ? await suspension.SuspendAsync(ownerId, "restore-all rolled back", actorId, cancellationToken).ConfigureAwait(false)
            : Result.Success();
    }
}

/// <summary>The store's requests on hold, shared by restore and restore-with-owner.</summary>
internal static class StoreRequestHolds
{
    /// <summary>No retry on a conflict: the steps span modules, so a conflict answers 409 and the caller sends it again.</summary>
    public static readonly TransactionOptions Once = new() { RetryOnConflict = false, MaxRetries = 0 };

    /// <summary>
    /// Releases the store's requests on hold (orders, bookings) back to their previous status, except those of a buyer
    /// still suspended (D61-D63). Idempotent: only requests still on hold are picked.
    /// </summary>
    public static async Task ReleaseAsync(IEnumerable<IOpenRequestHolds> holds, Guid storeId, Guid actorId, CancellationToken cancellationToken)
    {
        foreach (var requests in holds)
        {
            await requests.ReleaseAsync(HoldTarget.Store(storeId), actorId, cancellationToken).ConfigureAwait(false);
        }
    }
}

/// <summary>Who to name in the log when the other module's step has to be undone.</summary>
internal sealed record Compensation(IStoresCompensationLog Log, string Operation, Guid StoreId, Guid OwnerId);

internal static class AcrossModules
{
    /// <summary>
    /// Runs the store change and the other module's change as one step. No retry: a conflict surfaces as 409 and the
    /// caller reloads. When the other module changed but the store transaction did not commit, the other change is
    /// undone. The undo must be idempotent (it checks the current state first); if it fails it is logged and never
    /// thrown, so the original error stays the answer and the command can be sent again.
    /// </summary>
    public static async Task<Result> RunAsync(
        IStoresUnitOfWork unitOfWork,
        Func<Result> change,
        Func<CancellationToken, Task<Result>>? other,
        Func<CancellationToken, Task<Result>> undoOther,
        Compensation compensation,
        CancellationToken cancellationToken,
        Func<CancellationToken, Task>? notice = null)
    {
        var otherDone = false;
        Result outcome;
        try
        {
            outcome = await unitOfWork.ExecuteInTransactionAsync(
                async ct =>
                {
                    var changed = change();
                    if (changed.IsFailure)
                    {
                        return changed;
                    }

                    await unitOfWork.SaveChangesAsync(ct).ConfigureAwait(false);
                    if (other is null)
                    {
                        if (notice is not null)
                        {
                            await notice(ct).ConfigureAwait(false);
                        }

                        return Result.Success();
                    }

                    var result = await other(ct).ConfigureAwait(false);
                    otherDone = result.IsSuccess;
                    if (result.IsSuccess && notice is not null)
                    {
                        await notice(ct).ConfigureAwait(false);
                    }

                    return result;
                },
                new TransactionOptions { RetryOnConflict = false, MaxRetries = 0 },
                cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (otherDone)
        {
            await UndoAsync(undoOther, compensation, exception.GetType().Name).ConfigureAwait(false);
            throw;
        }

        // The other module changed but the store transaction did not commit (conflict, duplicate…): undo it.
        if (outcome.IsFailure && otherDone)
        {
            await UndoAsync(undoOther, compensation, outcome.Error.Code).ConfigureAwait(false);
        }

        return outcome;
    }

    private static async Task UndoAsync(Func<CancellationToken, Task<Result>> undoOther, Compensation compensation, string cause)
    {
        try
        {
            var undone = await undoOther(CancellationToken.None).ConfigureAwait(false);
            if (undone.IsSuccess)
            {
                compensation.Log.Undone(compensation.Operation, compensation.StoreId, compensation.OwnerId, cause);
            }
            else
            {
                compensation.Log.UndoFailed(compensation.Operation, compensation.StoreId, compensation.OwnerId, cause, undone.Error.Code, null);
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            compensation.Log.UndoFailed(compensation.Operation, compensation.StoreId, compensation.OwnerId, cause, exception.Message, exception);
        }
    }
}
