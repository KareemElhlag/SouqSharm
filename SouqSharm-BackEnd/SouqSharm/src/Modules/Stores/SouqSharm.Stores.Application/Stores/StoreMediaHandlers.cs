using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Messaging;
using SouqSharm.SharedKernel.Results;
using SouqSharm.SharedServices.Contracts.Notifications;
using SouqSharm.SharedServices.Contracts.Storage;
using SouqSharm.Stores.Application.Abstractions;
using SouqSharm.Stores.Domain.Errors;
using SouqSharm.Stores.Domain.Notifications;
using SouqSharm.Stores.Domain.Stores;

namespace SouqSharm.Stores.Application.Stores;

internal static class StoreMediaInput
{
    public static MediaKind Kind(string? kind) =>
        string.Equals(kind?.Trim(), "panorama360", StringComparison.OrdinalIgnoreCase) ? MediaKind.Panorama360 : MediaKind.Image;

    public static StoreMediaRole Role(string? role) => role?.Trim().ToUpperInvariant() switch
    {
        "LOGO" => StoreMediaRole.Logo,
        "COVER" => StoreMediaRole.Cover,
        _ => StoreMediaRole.Gallery,
    };

    public static Result<MediaItem> Item(string? fileKey, string? kind, int sortOrder)
    {
        var item = MediaItem.Create(fileKey, Kind(kind), sortOrder);
        return item.IsFailure ? item.Error.ForField("fileKey") : item;
    }
}

/// <summary>
/// Store photos and the object storage: a new key is claimed for the merchant before the store is saved (so nobody
/// attaches somebody else's upload), and keys the store no longer uses are released after the save.
/// </summary>
internal static class StoreFiles
{
    public static IReadOnlyCollection<string> Keys(Store store) =>
        store.Media.Select(m => m.Item.FileKey).ToHashSet(StringComparer.Ordinal);

    public static Task ReleaseRemovedAsync(IStoredObjects files, IReadOnlyCollection<string> before, Store store, CancellationToken cancellationToken)
    {
        var now = Keys(store);
        var removed = before.Where(k => !now.Contains(k)).ToList();
        return removed.Count == 0 ? Task.CompletedTask : files.ReleaseAsync(removed, cancellationToken);
    }
}

internal sealed class AddStoreMediaHandler(IStoreRepository stores, IStoresUnitOfWork unitOfWork, IStoredObjects files, IClock clock)
    : ICommandHandler<AddStoreMediaCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(AddStoreMediaCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var store = await stores.GetByOwnerAsync(command.MerchantId, cancellationToken).ConfigureAwait(false);
        if (store is null)
        {
            return StoreErrors.StoreNotFound;
        }

        var item = StoreMediaInput.Item(command.FileKey, command.Kind, command.SortOrder);
        if (item.IsFailure)
        {
            return item.Error;
        }

        var before = StoreFiles.Keys(store);
        var added = store.AddMedia(item.Value, StoreMediaInput.Role(command.Role), clock.UtcNow);
        if (added.IsFailure)
        {
            return added.Error;
        }

        var claimed = await files.ClaimAsync(item.Value.FileKey, command.MerchantId, StoragePurposes.StoreMedia, cancellationToken).ConfigureAwait(false);
        if (claimed.IsFailure)
        {
            return claimed.Error.ForField("fileKey");
        }

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await StoreFiles.ReleaseRemovedAsync(files, before, store, cancellationToken).ConfigureAwait(false);
        return added.Value;
    }
}

internal sealed class UpdateStoreMediaHandler(IStoreRepository stores, IStoresUnitOfWork unitOfWork, IStoredObjects files, IClock clock)
    : ICommandHandler<UpdateStoreMediaCommand>
{
    public async Task<Result> HandleAsync(UpdateStoreMediaCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var store = await stores.GetByOwnerAsync(command.MerchantId, cancellationToken).ConfigureAwait(false);
        if (store is null)
        {
            return StoreErrors.StoreNotFound;
        }

        var item = StoreMediaInput.Item(command.FileKey, command.Kind, command.SortOrder);
        if (item.IsFailure)
        {
            return item.Error;
        }

        var before = StoreFiles.Keys(store);
        var updated = store.UpdateMedia(command.MediaId, item.Value, clock.UtcNow);
        if (updated.IsFailure)
        {
            return updated;
        }

        if (!before.Contains(item.Value.FileKey))
        {
            var claimed = await files.ClaimAsync(item.Value.FileKey, command.MerchantId, StoragePurposes.StoreMedia, cancellationToken).ConfigureAwait(false);
            if (claimed.IsFailure)
            {
                return claimed.Error.ForField("fileKey");
            }
        }

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await StoreFiles.ReleaseRemovedAsync(files, before, store, cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }
}

internal sealed class RemoveStoreMediaHandler(IStoreRepository stores, IStoresUnitOfWork unitOfWork, IStoredObjects files)
    : ICommandHandler<RemoveStoreMediaCommand>
{
    public async Task<Result> HandleAsync(RemoveStoreMediaCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var store = await stores.GetByOwnerAsync(command.MerchantId, cancellationToken).ConfigureAwait(false);
        if (store is null)
        {
            return StoreErrors.StoreNotFound;
        }

        var before = StoreFiles.Keys(store);
        var removed = store.RemoveMedia(command.MediaId);
        if (removed.IsFailure)
        {
            return removed;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await StoreFiles.ReleaseRemovedAsync(files, before, store, cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }
}

internal sealed class ApproveStoreMediaHandler(
    IStoreRepository stores, IStoresUnitOfWork unitOfWork, IStoredObjects files, IClock clock, INotificationService notifications)
    : ICommandHandler<ApproveStoreMediaCommand>
{
    public async Task<Result> HandleAsync(ApproveStoreMediaCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        Store? store = null;
        IReadOnlyCollection<string> before = [];

        // The approval and its notice to the owner commit together.
        var approved = await unitOfWork.ExecuteInTransactionAsync<Result>(
            async ct =>
            {
                store = await stores.GetByIdAsync(new StoreId(command.StoreId), ct).ConfigureAwait(false);
                if (store is null)
                {
                    return StoreErrors.StoreNotFound;
                }

                before = StoreFiles.Keys(store);
                var decided = store.ApproveMedia(command.MediaId, command.ActorId, clock.UtcNow);
                if (decided.IsFailure)
                {
                    return decided;
                }

                await unitOfWork.SaveChangesAsync(ct).ConfigureAwait(false);
                await StoreNotices.SendAsync(
                    notifications,
                    store,
                    StoresNotifications.MediaApproved,
                    new Dictionary<string, string> { ["number"] = store.Number.Value, ["role"] = StoreNotices.RoleOf(store, command.MediaId) },
                    ct).ConfigureAwait(false);
                return Result.Success();
            },
            cancellationToken: cancellationToken).ConfigureAwait(false);

        // An approved logo/cover replaces the previous one: its file is released once the approval is committed.
        if (approved.IsSuccess && store is not null)
        {
            await StoreFiles.ReleaseRemovedAsync(files, before, store, cancellationToken).ConfigureAwait(false);
        }

        return approved;
    }
}

internal sealed class RejectStoreMediaHandler(IStoreRepository stores, IStoresUnitOfWork unitOfWork, IClock clock, INotificationService notifications)
    : StoreChangeHandler<RejectStoreMediaCommand>(stores, unitOfWork)
{
    protected override Guid StoreIdOf(RejectStoreMediaCommand command) => command.StoreId;

    protected override Result Change(Store store, RejectStoreMediaCommand command) =>
        store.RejectMedia(command.MediaId, command.Reason, command.ActorId, clock.UtcNow);

    protected override Task AfterSaveAsync(Store store, RejectStoreMediaCommand command, CancellationToken cancellationToken) =>
        StoreNotices.SendAsync(
            notifications,
            store,
            StoresNotifications.MediaRejected,
            new Dictionary<string, string>
            {
                ["number"] = store.Number.Value,
                ["role"] = StoreNotices.RoleOf(store, command.MediaId),
                ["reason"] = command.Reason?.Trim() ?? string.Empty,
            },
            cancellationToken);
}
