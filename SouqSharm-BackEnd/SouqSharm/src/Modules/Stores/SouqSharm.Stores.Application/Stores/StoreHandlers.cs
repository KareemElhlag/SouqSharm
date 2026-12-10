using SouqSharm.Identity.Contracts;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Messaging;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;
using SouqSharm.SharedServices.Contracts.Notifications;
using SouqSharm.SharedServices.Contracts.Storage;
using SouqSharm.Stores.Application.Abstractions;
using SouqSharm.Stores.Domain.Categories;
using SouqSharm.Stores.Domain.Errors;
using SouqSharm.Stores.Domain.Notifications;
using SouqSharm.Stores.Domain.Stores;

namespace SouqSharm.Stores.Application.Stores;

internal sealed class CreateStoreHandler(
    IStoreRepository stores,
    IStoreCategoryRepository categories,
    IStoreNumberSequence numbers,
    IStoresUnitOfWork unitOfWork,
    IClock clock,
    ISupportedLanguages languages) : ICommandHandler<CreateStoreCommand, CreateStoreResponse>
{
    public async Task<Result<CreateStoreResponse>> HandleAsync(CreateStoreCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var category = await categories.GetByIdAsync(new StoreCategoryId(command.CategoryId), cancellationToken).ConfigureAwait(false);
        if (category is null)
        {
            return Result.Failure<CreateStoreResponse>(StoreErrors.CategoryNotFound.ForField("categoryId"));
        }

        var currency = Currency.FromCode(command.CurrencyCode);
        if (currency.IsFailure)
        {
            return Result.Failure<CreateStoreResponse>(currency.Error.ForField("currency"));
        }

        var profile = StoreTexts.Profile(command.SourceLanguage, command.Name, command.Description, languages);
        if (profile.IsFailure)
        {
            return Result.Failure<CreateStoreResponse>(profile.Error);
        }

        var number = StoreNumber.From(await numbers.NextAsync(cancellationToken).ConfigureAwait(false));
        if (number.IsFailure)
        {
            return Result.Failure<CreateStoreResponse>(number.Error);
        }

        var store = Store.Create(number.Value, category, currency.Value, profile.Value, command.ActorId, clock.UtcNow);
        if (store.IsFailure)
        {
            return Result.Failure<CreateStoreResponse>(store.Error);
        }

        stores.Add(store.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return new CreateStoreResponse(store.Value.Id.Value, store.Value.Number.Value);
    }
}

internal sealed class LinkStoreOwnerHandler(
    IStoreRepository stores,
    IAccountDirectory accounts,
    IStoresUnitOfWork unitOfWork,
    IClock clock,
    INotificationService notifications) : ICommandHandler<LinkStoreOwnerCommand>
{
    public async Task<Result> HandleAsync(LinkStoreOwnerCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        return await unitOfWork.ExecuteInTransactionAsync<Result>(
            async ct =>
            {
                var store = await stores.GetByIdAsync(new StoreId(command.StoreId), ct).ConfigureAwait(false);
                if (store is null)
                {
                    return StoreErrors.StoreNotFound;
                }

                var eligible = await OwnerRules.CheckAsync(command.UserId, accounts, stores, ct).ConfigureAwait(false);
                if (eligible.IsFailure)
                {
                    return eligible;
                }

                var linked = store.LinkOwner(command.UserId, command.ActorId, clock.UtcNow);
                if (linked.IsFailure)
                {
                    return linked;
                }

                // Two links racing for the same merchant: the unique index on the owner answers (GEN.Duplicate, 409).
                await unitOfWork.SaveChangesAsync(ct).ConfigureAwait(false);
                await StoreNotices.OwnerLinkedAsync(notifications, store, ct).ConfigureAwait(false);
                return Result.Success();
            },
            cancellationToken: cancellationToken).ConfigureAwait(false);
    }
}

internal sealed class TransferStoreOwnerHandler(
    IStoreRepository stores,
    IAccountDirectory accounts,
    IStoresUnitOfWork unitOfWork,
    IClock clock,
    INotificationService notifications) : ICommandHandler<TransferStoreOwnerCommand>
{
    public async Task<Result> HandleAsync(TransferStoreOwnerCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        return await unitOfWork.ExecuteInTransactionAsync<Result>(
            async ct =>
            {
                var store = await stores.GetByIdAsync(new StoreId(command.StoreId), ct).ConfigureAwait(false);
                if (store is null)
                {
                    return StoreErrors.StoreNotFound;
                }

                var eligible = await OwnerRules.CheckAsync(command.NewUserId, accounts, stores, ct).ConfigureAwait(false);
                if (eligible.IsFailure)
                {
                    return eligible;
                }

                var previousOwner = store.Owner?.UserId;
                var moved = store.TransferOwner(command.NewUserId, command.ActorId, clock.UtcNow);
                if (moved.IsFailure)
                {
                    return moved;
                }

                await unitOfWork.SaveChangesAsync(ct).ConfigureAwait(false);

                // Both notices are saved in this transaction (the notification engine joins it), so the old owner hears
                // about the transfer only if it committed.
                await StoreNotices.OwnerLinkedAsync(notifications, store, ct).ConfigureAwait(false);
                if (previousOwner is { } previous && previous != command.NewUserId)
                {
                    await StoreNotices.OwnerRemovedAsync(notifications, previous, store, ct).ConfigureAwait(false);
                }

                return Result.Success();
            },
            cancellationToken: cancellationToken).ConfigureAwait(false);
    }
}

/// <summary>
/// Who may own a store: an active merchant account that owns no other store. A merchant with an email must have
/// confirmed it; a merchant who signed up with a phone only is checked by the team when it links the account
/// (phone verification is not built yet).
/// </summary>
internal static class OwnerRules
{
    public static async Task<Result> CheckAsync(Guid userId, IAccountDirectory accounts, IStoreRepository stores, CancellationToken cancellationToken)
    {
        var account = await accounts.FindAsync(userId, cancellationToken).ConfigureAwait(false);
        if (account is null)
        {
            return StoreErrors.AccountNotFound.ForField("userId");
        }

        if (account.Kind != AccountKind.Merchant)
        {
            return StoreErrors.NotMerchant.ForField("userId");
        }

        if (!account.IsActive)
        {
            return StoreErrors.AccountInactive.ForField("userId");
        }

        if (account.HasEmail && !account.EmailConfirmed)
        {
            return StoreErrors.AccountNotVerified.ForField("userId");
        }

        return await stores.IsOwnerAsync(userId, cancellationToken).ConfigureAwait(false)
            ? StoreErrors.MerchantHasStore.ForField("userId")
            : Result.Success();
    }
}

/// <summary>Loads a store, runs one change on it, saves. Most team commands are exactly this.</summary>
internal abstract class StoreChangeHandler<TCommand>(IStoreRepository stores, IStoresUnitOfWork unitOfWork) : ICommandHandler<TCommand>
    where TCommand : ICommand
{
    public async Task<Result> HandleAsync(TCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        // One transaction: the change and its notice to the owner (AfterSaveAsync) commit together.
        return await unitOfWork.ExecuteInTransactionAsync<Result>(
            async ct =>
            {
                var store = await stores.GetByIdAsync(new StoreId(StoreIdOf(command)), ct).ConfigureAwait(false);
                if (store is null)
                {
                    return StoreErrors.StoreNotFound;
                }

                var changed = Change(store, command);
                if (changed.IsFailure)
                {
                    return changed;
                }

                await unitOfWork.SaveChangesAsync(ct).ConfigureAwait(false);
                await AfterSaveAsync(store, command, ct).ConfigureAwait(false);
                return Result.Success();
            },
            Options,
            cancellationToken).ConfigureAwait(false);
    }

    /// <summary>The transaction options; null = the default (retry on a conflict).</summary>
    protected virtual TransactionOptions? Options => null;

    /// <summary>Runs inside the transaction once the change is saved (e.g. a notice to the owner). Nothing by default.</summary>
    protected virtual Task AfterSaveAsync(Store store, TCommand command, CancellationToken cancellationToken) => Task.CompletedTask;

    protected abstract Guid StoreIdOf(TCommand command);

    protected abstract Result Change(Store store, TCommand command);
}

internal sealed class UnlinkStoreOwnerHandler(IStoreRepository stores, IStoresUnitOfWork unitOfWork, IClock clock)
    : StoreChangeHandler<UnlinkStoreOwnerCommand>(stores, unitOfWork)
{
    protected override Guid StoreIdOf(UnlinkStoreOwnerCommand command) => command.StoreId;

    protected override Result Change(Store store, UnlinkStoreOwnerCommand command) => store.UnlinkOwner(command.ActorId, clock.UtcNow);
}

internal sealed class ActivateStoreHandler(IStoreRepository stores, IStoresUnitOfWork unitOfWork, IClock clock)
    : StoreChangeHandler<ActivateStoreCommand>(stores, unitOfWork)
{
    protected override Guid StoreIdOf(ActivateStoreCommand command) => command.StoreId;

    protected override Result Change(Store store, ActivateStoreCommand command) => store.Activate(command.ActorId, clock.UtcNow);
}

internal sealed class SuspendStoreHandler(IStoreRepository stores, IStoresUnitOfWork unitOfWork, IClock clock, INotificationService notifications)
    : StoreChangeHandler<SuspendStoreCommand>(stores, unitOfWork)
{
    protected override Guid StoreIdOf(SuspendStoreCommand command) => command.StoreId;

    protected override Result Change(Store store, SuspendStoreCommand command) => store.Suspend(command.Reason, command.ActorId, clock.UtcNow);

    protected override Task AfterSaveAsync(Store store, SuspendStoreCommand command, CancellationToken cancellationToken) =>
        StoreNotices.SuspendedAsync(notifications, store, command.Reason, cancellationToken);
}

/// <summary>
/// Suspended to Active. The store's requests on hold go back too (the same rule as restore-with-owner: not those of a
/// buyer still suspended), in the store transaction; Commerce and Bookables join it. Run once, no retry on a conflict:
/// the caller reloads and sends it again, and a second release only finds what is still on hold.
/// </summary>
internal sealed class RestoreStoreHandler(
    IStoreRepository stores,
    IStoresUnitOfWork unitOfWork,
    IClock clock,
    INotificationService notifications,
    IEnumerable<IOpenRequestHolds> holds)
    : StoreChangeHandler<RestoreStoreCommand>(stores, unitOfWork)
{
    protected override TransactionOptions? Options => StoreRequestHolds.Once;

    protected override Guid StoreIdOf(RestoreStoreCommand command) => command.StoreId;

    protected override Result Change(Store store, RestoreStoreCommand command) => store.Restore(command.Note, command.ActorId, clock.UtcNow);

    protected override async Task AfterSaveAsync(Store store, RestoreStoreCommand command, CancellationToken cancellationToken)
    {
        await StoreRequestHolds.ReleaseAsync(holds, command.StoreId, command.ActorId, cancellationToken).ConfigureAwait(false);
        await StoreNotices.RestoredAsync(notifications, store, cancellationToken).ConfigureAwait(false);
    }
}

internal sealed class CloseStoreHandler(IStoreRepository stores, IStoresUnitOfWork unitOfWork, IClock clock)
    : StoreChangeHandler<CloseStoreCommand>(stores, unitOfWork)
{
    protected override Guid StoreIdOf(CloseStoreCommand command) => command.StoreId;

    protected override Result Change(Store store, CloseStoreCommand command) => store.Close(command.Reason, command.ActorId, clock.UtcNow);
}

internal sealed class ChangeStoreCapabilitiesHandler(IStoreRepository stores, IStoresUnitOfWork unitOfWork, IClock clock)
    : StoreChangeHandler<ChangeStoreCapabilitiesCommand>(stores, unitOfWork)
{
    protected override Guid StoreIdOf(ChangeStoreCapabilitiesCommand command) => command.StoreId;

    protected override Result Change(Store store, ChangeStoreCapabilitiesCommand command) =>
        store.ChangeCapabilities((StoreCapabilities)command.Capabilities, command.ActorId, clock.UtcNow);
}

internal sealed class SetStore360MediaHandler(IStoreRepository stores, IStoresUnitOfWork unitOfWork)
    : StoreChangeHandler<SetStore360MediaCommand>(stores, unitOfWork)
{
    protected override Guid StoreIdOf(SetStore360MediaCommand command) => command.StoreId;

    protected override Result Change(Store store, SetStore360MediaCommand command) => store.SetAllows360Media(command.Allowed);
}

internal sealed class RejectStoreProfileHandler(IStoreRepository stores, IStoresUnitOfWork unitOfWork, IClock clock, INotificationService notifications)
    : StoreChangeHandler<RejectStoreProfileCommand>(stores, unitOfWork)
{
    protected override Guid StoreIdOf(RejectStoreProfileCommand command) => command.StoreId;

    protected override Result Change(Store store, RejectStoreProfileCommand command) =>
        store.RejectProfileEdit(command.RevisionId, command.Reason, command.ActorId, clock.UtcNow);

    protected override Task AfterSaveAsync(Store store, RejectStoreProfileCommand command, CancellationToken cancellationToken) =>
        StoreNotices.SendAsync(
            notifications,
            store,
            StoresNotifications.ProfileRejected,
            new Dictionary<string, string> { ["number"] = store.Number.Value, ["reason"] = command.Reason?.Trim() ?? string.Empty },
            cancellationToken);
}

internal sealed class ApproveStoreProfileHandler(
    IStoreRepository stores, IStoresUnitOfWork unitOfWork, IClock clock, ISupportedLanguages languages, INotificationService notifications)
    : StoreChangeHandler<ApproveStoreProfileCommand>(stores, unitOfWork)
{
    protected override Guid StoreIdOf(ApproveStoreProfileCommand command) => command.StoreId;

    protected override Task AfterSaveAsync(Store store, ApproveStoreProfileCommand command, CancellationToken cancellationToken) =>
        StoreNotices.SendAsync(
            notifications,
            store,
            StoresNotifications.ProfileApproved,
            new Dictionary<string, string> { ["number"] = store.Number.Value },
            cancellationToken);

    protected override Result Change(Store store, ApproveStoreProfileCommand command)
    {
        var pending = store.PendingProfileEdit;
        if (pending is null)
        {
            return StoreErrors.NoPendingEdit;
        }

        var final = StoreTexts.Translations(pending.Proposed.SourceLanguage, command.Names, command.Descriptions, languages);
        return final.IsFailure
            ? final.Error
            : store.ApproveProfileEdit(command.RevisionId, final.Value, languages.All, command.ActorId, clock.UtcNow);
    }
}

internal sealed class SetStoreProfileHandler(
    IStoreRepository stores, IStoresUnitOfWork unitOfWork, IClock clock, ISupportedLanguages languages)
    : StoreChangeHandler<SetStoreProfileCommand>(stores, unitOfWork)
{
    protected override Guid StoreIdOf(SetStoreProfileCommand command) => command.StoreId;

    protected override Result Change(Store store, SetStoreProfileCommand command)
    {
        if (!LanguageCode.TryParse(command.SourceLanguage, out var source) || !languages.IsSupported(source))
        {
            return StoreErrors.LanguageUnsupported.ForField("sourceLanguage");
        }

        var final = StoreTexts.Translations(source, command.Names, command.Descriptions, languages);
        return final.IsFailure
            ? final.Error
            : store.SetProfileWithoutOwner(final.Value, languages.All, command.ActorId, clock.UtcNow);
    }
}

internal sealed class SubmitStoreProfileHandler(IStoreRepository stores, IStoresUnitOfWork unitOfWork, IClock clock, ISupportedLanguages languages)
    : ICommandHandler<SubmitStoreProfileCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(SubmitStoreProfileCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var store = await stores.GetByOwnerAsync(command.MerchantId, cancellationToken).ConfigureAwait(false);
        if (store is null)
        {
            return Result.Failure<Guid>(StoreErrors.StoreNotFound);
        }

        var profile = StoreTexts.Profile(command.SourceLanguage, command.Name, command.Description, languages);
        if (profile.IsFailure)
        {
            return Result.Failure<Guid>(profile.Error);
        }

        var submitted = store.SubmitProfileEdit(profile.Value, command.MerchantId, clock.UtcNow);
        if (submitted.IsFailure)
        {
            return submitted;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return submitted;
    }
}

internal sealed class GetStoreHandler(IStoreRepository stores, IStoredObjects files) : IQueryHandler<GetStoreQuery, StoreDetailsResponse>
{
    public async Task<Result<StoreDetailsResponse>> HandleAsync(GetStoreQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var store = await stores.GetByIdAsync(new StoreId(query.StoreId), cancellationToken).ConfigureAwait(false);
        return store is null ? Result.Failure<StoreDetailsResponse>(StoreErrors.StoreNotFound) : StoreViews.Details(store, files.ReadUrls(StoreFiles.Keys(store)));
    }
}

internal sealed class GetMyStoreHandler(IStoreRepository stores, IStoredObjects files) : IQueryHandler<GetMyStoreQuery, StoreDetailsResponse>
{
    public async Task<Result<StoreDetailsResponse>> HandleAsync(GetMyStoreQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var store = await stores.GetByOwnerAsync(query.MerchantId, cancellationToken).ConfigureAwait(false);
        return store is null ? Result.Failure<StoreDetailsResponse>(StoreErrors.StoreNotFound) : StoreViews.Details(store, files.ReadUrls(StoreFiles.Keys(store)));
    }
}
