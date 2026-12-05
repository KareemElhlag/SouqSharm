using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Messaging;
using SouqSharm.SharedKernel.Results;
using SouqSharm.Stores.Application.Abstractions;
using SouqSharm.Stores.Domain.Errors;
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

internal sealed class AddStoreMediaHandler(IStoreRepository stores, IStoresUnitOfWork unitOfWork, IClock clock) : ICommandHandler<AddStoreMediaCommand, Guid>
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

        var added = store.AddMedia(item.Value, StoreMediaInput.Role(command.Role), clock.UtcNow);
        if (added.IsFailure)
        {
            return added.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return added.Value;
    }
}

internal sealed class UpdateStoreMediaHandler(IStoreRepository stores, IStoresUnitOfWork unitOfWork, IClock clock) : ICommandHandler<UpdateStoreMediaCommand>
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

        var updated = store.UpdateMedia(command.MediaId, item.Value, clock.UtcNow);
        if (updated.IsFailure)
        {
            return updated;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }
}

internal sealed class RemoveStoreMediaHandler(IStoreRepository stores, IStoresUnitOfWork unitOfWork) : ICommandHandler<RemoveStoreMediaCommand>
{
    public async Task<Result> HandleAsync(RemoveStoreMediaCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var store = await stores.GetByOwnerAsync(command.MerchantId, cancellationToken).ConfigureAwait(false);
        if (store is null)
        {
            return StoreErrors.StoreNotFound;
        }

        var removed = store.RemoveMedia(command.FileKey?.Trim() ?? string.Empty);
        if (removed.IsFailure)
        {
            return removed;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }
}

internal sealed class ApproveStoreMediaHandler(IStoreRepository stores, IStoresUnitOfWork unitOfWork, IClock clock)
    : StoreChangeHandler<ApproveStoreMediaCommand>(stores, unitOfWork)
{
    protected override Guid StoreIdOf(ApproveStoreMediaCommand command) => command.StoreId;

    protected override Result Change(Store store, ApproveStoreMediaCommand command) =>
        store.ApproveMedia(command.MediaId, command.ActorId, clock.UtcNow);
}

internal sealed class RejectStoreMediaHandler(IStoreRepository stores, IStoresUnitOfWork unitOfWork, IClock clock)
    : StoreChangeHandler<RejectStoreMediaCommand>(stores, unitOfWork)
{
    protected override Guid StoreIdOf(RejectStoreMediaCommand command) => command.StoreId;

    protected override Result Change(Store store, RejectStoreMediaCommand command) =>
        store.RejectMedia(command.MediaId, command.Reason, command.ActorId, clock.UtcNow);
}
