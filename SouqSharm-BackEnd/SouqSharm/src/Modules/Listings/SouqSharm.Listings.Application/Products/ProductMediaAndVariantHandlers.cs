using SouqSharm.Listings.Application.Abstractions;
using SouqSharm.Listings.Application.Common;
using SouqSharm.Listings.Domain.Errors;
using SouqSharm.Listings.Domain.Products;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Messaging;
using SouqSharm.SharedKernel.Paging;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;
using SouqSharm.SharedServices.Contracts.Storage;
using SouqSharm.Stores.Contracts;

namespace SouqSharm.Listings.Application.Products;

/// <summary>Adds a photo from an upload (purpose "product-media"): the upload is claimed for the merchant first.</summary>
internal sealed class AddProductMediaHandler(IStoreDirectory stores, IProductRepository products, IListingsUnitOfWork unitOfWork, IStoredObjects files, IClock clock)
    : ICommandHandler<AddProductMediaCommand>
{
    public async Task<Result> HandleAsync(AddProductMediaCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var scope = await MerchantScope.ProductAsync(stores, products, command.MerchantId, command.ProductId, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return scope.Error;
        }

        var kind = string.Equals(command.Kind?.Trim(), "panorama360", StringComparison.OrdinalIgnoreCase) ? MediaKind.Panorama360 : MediaKind.Image;
        var item = MediaItem.Create(command.FileKey, kind, command.SortOrder);
        if (item.IsFailure)
        {
            return item.Error.ForField("fileKey");
        }

        var before = ProductFiles.Keys(scope.Value.Product);
        var added = scope.Value.Product.AddMedia(item.Value, scope.Value.Store.Allows360Media, clock.UtcNow);
        if (added.IsFailure)
        {
            return added;
        }

        var claimed = await files.ClaimAsync(item.Value.FileKey, command.MerchantId, StoragePurposes.ProductMedia, cancellationToken).ConfigureAwait(false);
        if (claimed.IsFailure)
        {
            return claimed.Error.ForField("fileKey");
        }

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await ProductFiles.ReleaseRemovedAsync(files, before, scope.Value.Product, cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }
}

internal sealed class RemoveProductMediaHandler(IStoreDirectory stores, IProductRepository products, IListingsUnitOfWork unitOfWork, IStoredObjects files, IClock clock)
    : ICommandHandler<RemoveProductMediaCommand>
{
    public async Task<Result> HandleAsync(RemoveProductMediaCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var scope = await MerchantScope.ProductAsync(stores, products, command.MerchantId, command.ProductId, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return scope.Error;
        }

        var before = ProductFiles.Keys(scope.Value.Product);
        var removed = scope.Value.Product.RemoveMedia(command.FileKey?.Trim() ?? string.Empty, clock.UtcNow);
        if (removed.IsFailure)
        {
            return removed;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await ProductFiles.ReleaseRemovedAsync(files, before, scope.Value.Product, cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }
}

internal static class ProductFiles
{
    public static IReadOnlyCollection<string> Keys(Product product) =>
        product.Media.Select(m => m.FileKey).ToHashSet(StringComparer.Ordinal);

    public static Task ReleaseRemovedAsync(IStoredObjects files, IReadOnlyCollection<string> before, Product product, CancellationToken cancellationToken)
    {
        var now = Keys(product);
        var removed = before.Where(k => !now.Contains(k)).ToList();
        return removed.Count == 0 ? Task.CompletedTask : files.ReleaseAsync(removed, cancellationToken);
    }
}

internal sealed class UpdateVariantHandler(IStoreDirectory stores, IProductRepository products, IListingsUnitOfWork unitOfWork, IClock clock)
    : MerchantProductChangeHandler<UpdateVariantCommand>(stores, products, unitOfWork)
{
    protected override (Guid MerchantId, Guid ProductId) Target(UpdateVariantCommand command) => (command.MerchantId, command.ProductId);

    protected override Result Change(StoreInfo store, Product product, UpdateVariantCommand command)
    {
        var sku = ListingTexts.OptionalSku(command.Sku);
        return sku.IsFailure ? sku.Error : product.UpdateVariant(command.VariantId, command.Color, command.Size, sku.Value, clock.UtcNow);
    }
}

internal sealed class UnarchiveProductHandler(IStoreDirectory stores, IProductRepository products, IListingsUnitOfWork unitOfWork, IClock clock)
    : MerchantProductChangeHandler<UnarchiveProductCommand>(stores, products, unitOfWork)
{
    protected override (Guid MerchantId, Guid ProductId) Target(UnarchiveProductCommand command) => (command.MerchantId, command.ProductId);

    protected override Result Change(StoreInfo store, Product product, UnarchiveProductCommand command) => product.Unarchive(clock.UtcNow);
}

internal sealed class ListStockMovementsHandler(IStoreDirectory stores, IProductRepository products, IProductQueries queries)
    : IQueryHandler<ListStockMovementsQuery, PagedList<StockMovementItem>>
{
    public async Task<Result<PagedList<StockMovementItem>>> HandleAsync(ListStockMovementsQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var scope = await MerchantScope.ProductAsync(stores, products, query.MerchantId, query.ProductId, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return scope.Error;
        }

        return await queries.StockMovementsAsync(scope.Value.Product.Id, new PageRequest(query.Page, query.PageSize), cancellationToken).ConfigureAwait(false);
    }
}
