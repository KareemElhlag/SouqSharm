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
/// suspended, the account is reactivated again (compensation) — until the shared cross-module transaction (S2) exists.
/// </summary>
internal sealed class SuspendStoreAndOwnerHandler(
    IStoreRepository stores,
    IAccountDirectory accounts,
    IAccountSuspension suspension,
    IStoresUnitOfWork unitOfWork,
    IClock clock,
    INotificationService notifications,
    IEnumerable<IOpenRequestHolds> holds) : ICommandHandler<SuspendStoreAndOwnerCommand>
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
            undoOther: ct => suspension.ReactivateAsync(ownerId.Value, command.ActorId, ct),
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
}

/// <summary>"Restore all": the store back to Active and the owner's account reactivated, together.</summary>
internal sealed class RestoreStoreAndOwnerHandler(
    IStoreRepository stores,
    IAccountDirectory accounts,
    IAccountSuspension suspension,
    IStoresUnitOfWork unitOfWork,
    IClock clock,
    INotificationService notifications,
    IEnumerable<IOpenRequestHolds> holds) : ICommandHandler<RestoreStoreAndOwnerCommand>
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
            undoOther: ct => suspension.SuspendAsync(ownerId.Value, "restore-all rolled back", command.ActorId, ct),
            cancellationToken,
            notice: async ct =>
            {
                // The store's requests on hold go back to the status they had, in the store transaction.
                foreach (var requests in holds)
                {
                    await requests.ReleaseAsync(HoldTarget.Store(command.StoreId), command.ActorId, ct).ConfigureAwait(false);
                }

                await StoreNotices.RestoredAsync(notifications, store, ct).ConfigureAwait(false);
            }).ConfigureAwait(false);
    }
}

internal static class AcrossModules
{
    /// <summary>
    /// Runs the store change and the other module's change as one step. No retry: the other module's step is not
    /// idempotent, so a conflict surfaces as 409 and the caller reloads.
    /// </summary>
    public static async Task<Result> RunAsync(
        IStoresUnitOfWork unitOfWork,
        Func<Result> change,
        Func<CancellationToken, Task<Result>>? other,
        Func<CancellationToken, Task<Result>> undoOther,
        CancellationToken cancellationToken,
        Func<CancellationToken, Task>? notice = null)
    {
        var otherDone = false;
        try
        {
            var outcome = await unitOfWork.ExecuteInTransactionAsync(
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

            // The other module changed but the store transaction did not commit (conflict, duplicate…): undo it.
            if (outcome.IsFailure && otherDone)
            {
                await undoOther(CancellationToken.None).ConfigureAwait(false);
            }

            return outcome;
        }
        catch when (otherDone)
        {
            await undoOther(CancellationToken.None).ConfigureAwait(false);
            throw;
        }
    }
}
