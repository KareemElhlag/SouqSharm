using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Messaging;
using SouqSharm.SharedKernel.Results;
using SouqSharm.Stores.Application.Abstractions;
using SouqSharm.Stores.Domain.Errors;
using SouqSharm.Stores.Domain.Stores;

namespace SouqSharm.Stores.Application.Stores;

internal sealed class AddStoreMediaHandler(IStoreRepository stores, IStoresUnitOfWork unitOfWork, IClock clock) : ICommandHandler<AddStoreMediaCommand>
{
    public async Task<Result> HandleAsync(AddStoreMediaCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var store = await stores.GetByOwnerAsync(command.MerchantId, cancellationToken).ConfigureAwait(false);
        if (store is null)
        {
            return StoreErrors.StoreNotFound;
        }

        var kind = string.Equals(command.Kind, "panorama360", StringComparison.OrdinalIgnoreCase) ? MediaKind.Panorama360 : MediaKind.Image;
        var role = command.Role?.Trim().ToUpperInvariant() switch
        {
            "LOGO" => StoreMediaRole.Logo,
            "COVER" => StoreMediaRole.Cover,
            _ => StoreMediaRole.Gallery,
        };

        var item = MediaItem.Create(command.FileKey, kind, command.SortOrder);
        if (item.IsFailure)
        {
            return item.Error.ForField("fileKey");
        }

        var added = store.AddMedia(item.Value, role, clock.UtcNow);
        if (added.IsFailure)
        {
            return added;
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
