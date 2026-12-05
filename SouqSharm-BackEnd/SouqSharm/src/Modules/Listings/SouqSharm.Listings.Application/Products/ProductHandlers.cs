using SouqSharm.SharedServices.Contracts.Storage;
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
using SouqSharm.Stores.Contracts;

namespace SouqSharm.Listings.Application.Products;

internal sealed class CreateProductHandler(
    IStoreDirectory stores,
    IProductRepository products,
    IProductCategoryRepository categories,
    IListingsUnitOfWork unitOfWork,
    IClock clock,
    ISupportedLanguages languages) : ICommandHandler<CreateProductCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(CreateProductCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var store = await MerchantScope.StoreAsync(stores, command.MerchantId, cancellationToken).ConfigureAwait(false);
        if (store.IsFailure)
        {
            return store.Error;
        }

        if (!store.Value.CanSellProducts)
        {
            return ListingErrors.CapabilityNotAllowed;
        }

        var category = await categories.GetByIdAsync(new ProductCategoryId(command.CategoryId), cancellationToken).ConfigureAwait(false);
        if (category is null)
        {
            return ListingErrors.CategoryNotFound.ForField("categoryId");
        }

        if (!category.IsActive)
        {
            return ListingErrors.CategoryInactive.ForField("categoryId");
        }

        if (command.InitialStock < 0)
        {
            return ListingErrors.StockQuantityInvalid.ForField("initialStock");
        }

        var language = ListingTexts.Language(command.SourceLanguage, languages);
        if (language.IsFailure)
        {
            return language.Error;
        }

        var parts = Parts.Read(language.Value, command.Name, command.Description, command.Features, command.Price, command.Barcode, command.Sku, store.Value);
        if (parts.IsFailure)
        {
            return parts.Error;
        }

        var now = clock.UtcNow;
        var (content, price, barcode, sku) = parts.Value;
        var created = Product.Create(store.Value.StoreId, category.Id, content, price, barcode, sku, command.MerchantId, now);
        if (created.IsFailure)
        {
            return created.Error;
        }

        if (command.InitialStock > 0)
        {
            var stocked = created.Value.ApplyStock([new StockChange(null, StockChangeMode.Set, command.InitialStock)], StockSource.Manual, null, command.MerchantId, now);
            if (stocked.IsFailure)
            {
                return stocked.Error;
            }
        }

        products.Add(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return created.Value.Id.Value;
    }
}

internal sealed class UpdateProductHandler(
    IStoreDirectory stores,
    IProductRepository products,
    IProductCategoryRepository categories,
    IListingsUnitOfWork unitOfWork,
    IClock clock) : ICommandHandler<UpdateProductCommand>
{
    public async Task<Result> HandleAsync(UpdateProductCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var scope = await MerchantScope.ProductAsync(stores, products, command.MerchantId, command.ProductId, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return scope.Error;
        }

        var (store, product) = scope.Value;
        var category = await categories.GetByIdAsync(new ProductCategoryId(command.CategoryId), cancellationToken).ConfigureAwait(false);
        if (category is null)
        {
            return ListingErrors.CategoryNotFound.ForField("categoryId");
        }

        if (!category.IsActive && category.Id != product.CategoryId)
        {
            return ListingErrors.CategoryInactive.ForField("categoryId");
        }

        var parts = Parts.Read(product.Content.SourceLanguage, command.Name, command.Description, command.Features, command.Price, command.Barcode, command.Sku, store);
        if (parts.IsFailure)
        {
            return parts.Error;
        }

        var (content, price, barcode, sku) = parts.Value;
        var updated = product.UpdateDetails(category.Id, content, price, barcode, sku, clock.UtcNow);
        if (updated.IsFailure)
        {
            return updated;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }
}

/// <summary>Reads the merchant's product fields into domain values (one error list for the form).</summary>
internal static class Parts
{
    public static Result<(ProductContent Content, Money Price, Barcode? Barcode, Sku? Sku)> Read(
        LanguageCode language,
        string? name,
        string? description,
        IReadOnlyList<string>? features,
        decimal priceAmount,
        string? barcodeText,
        string? skuText,
        StoreInfo store)
    {
        var content = ListingTexts.Content(language, name, description, features);
        var price = ListingTexts.Price(priceAmount, store, "price");
        var barcode = ListingTexts.OptionalBarcode(barcodeText);
        var sku = ListingTexts.OptionalSku(skuText);

        var errors = new[] { content.IsFailure ? content.Error : null, price.IsFailure ? price.Error : null, barcode.IsFailure ? barcode.Error : null, sku.IsFailure ? sku.Error : null }
            .OfType<Error>()
            .ToList();
        if (errors.Count > 0)
        {
            return errors.Count == 1 ? errors[0] : new ValidationError(errors);
        }

        if (price.Value.Amount <= 0)
        {
            return ListingErrors.PriceInvalid.ForField("price");
        }

        return (content.Value, price.Value, barcode.Value, sku.Value);
    }
}

/// <summary>Loads the merchant's product, runs one change, saves. Most merchant product commands are exactly this.</summary>
internal abstract class MerchantProductChangeHandler<TCommand>(IStoreDirectory stores, IProductRepository products, IListingsUnitOfWork unitOfWork)
    : ICommandHandler<TCommand>
    where TCommand : ICommand
{
    public async Task<Result> HandleAsync(TCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var (merchantId, productId) = Target(command);
        var scope = await MerchantScope.ProductAsync(stores, products, merchantId, productId, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return scope.Error;
        }

        var changed = Change(scope.Value.Store, scope.Value.Product, command);
        if (changed.IsFailure)
        {
            return changed;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }

    protected abstract (Guid MerchantId, Guid ProductId) Target(TCommand command);

    protected abstract Result Change(StoreInfo store, Product product, TCommand command);
}

internal sealed class RemoveVariantHandler(IStoreDirectory stores, IProductRepository products, IListingsUnitOfWork unitOfWork, IClock clock)
    : MerchantProductChangeHandler<RemoveVariantCommand>(stores, products, unitOfWork)
{
    protected override (Guid MerchantId, Guid ProductId) Target(RemoveVariantCommand command) => (command.MerchantId, command.ProductId);

    protected override Result Change(StoreInfo store, Product product, RemoveVariantCommand command) =>
        product.RemoveVariant(command.VariantId, clock.UtcNow);
}

internal sealed class UpdateExtraHandler(IStoreDirectory stores, IProductRepository products, IListingsUnitOfWork unitOfWork, IClock clock)
    : MerchantProductChangeHandler<UpdateExtraCommand>(stores, products, unitOfWork)
{
    protected override (Guid MerchantId, Guid ProductId) Target(UpdateExtraCommand command) => (command.MerchantId, command.ProductId);

    protected override Result Change(StoreInfo store, Product product, UpdateExtraCommand command)
    {
        var name = LocalizedText.Create(product.Content.SourceLanguage, command.Name ?? string.Empty);
        if (name.IsFailure)
        {
            return name.Error.ForField("name");
        }

        var price = ListingTexts.Price(command.Price, store, "price");
        return price.IsFailure
            ? price.Error
            : product.UpdateExtra(command.ExtraId, name.Value, price.Value, command.IsAvailable, clock.UtcNow);
    }
}

internal sealed class RemoveExtraHandler(IStoreDirectory stores, IProductRepository products, IListingsUnitOfWork unitOfWork, IClock clock)
    : MerchantProductChangeHandler<RemoveExtraCommand>(stores, products, unitOfWork)
{
    protected override (Guid MerchantId, Guid ProductId) Target(RemoveExtraCommand command) => (command.MerchantId, command.ProductId);

    protected override Result Change(StoreInfo store, Product product, RemoveExtraCommand command) =>
        product.RemoveExtra(command.ExtraId, clock.UtcNow);
}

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

internal sealed class ArchiveProductHandler(IStoreDirectory stores, IProductRepository products, IListingsUnitOfWork unitOfWork, IClock clock)
    : MerchantProductChangeHandler<ArchiveProductCommand>(stores, products, unitOfWork)
{
    protected override (Guid MerchantId, Guid ProductId) Target(ArchiveProductCommand command) => (command.MerchantId, command.ProductId);

    protected override Result Change(StoreInfo store, Product product, ArchiveProductCommand command) => product.Archive(clock.UtcNow);
}

internal sealed class AddVariantHandler(IStoreDirectory stores, IProductRepository products, IListingsUnitOfWork unitOfWork, IClock clock)
    : ICommandHandler<AddVariantCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(AddVariantCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var scope = await MerchantScope.ProductAsync(stores, products, command.MerchantId, command.ProductId, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return scope.Error;
        }

        var sku = ListingTexts.OptionalSku(command.Sku);
        if (sku.IsFailure)
        {
            return sku.Error;
        }

        var added = scope.Value.Product.AddVariant(command.Color, command.Size, sku.Value, command.InitialStock, command.MerchantId, clock.UtcNow);
        if (added.IsFailure)
        {
            return added;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return added;
    }
}

internal sealed class AddExtraHandler(IStoreDirectory stores, IProductRepository products, IListingsUnitOfWork unitOfWork, IClock clock)
    : ICommandHandler<AddExtraCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(AddExtraCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var scope = await MerchantScope.ProductAsync(stores, products, command.MerchantId, command.ProductId, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return scope.Error;
        }

        var (store, product) = scope.Value;
        var name = LocalizedText.Create(product.Content.SourceLanguage, command.Name ?? string.Empty);
        if (name.IsFailure)
        {
            return name.Error.ForField("name");
        }

        var price = ListingTexts.Price(command.Price, store, "price");
        if (price.IsFailure)
        {
            return price.Error;
        }

        var added = product.AddExtra(name.Value, price.Value, clock.UtcNow);
        if (added.IsFailure)
        {
            return added;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return added;
    }
}

/// <summary>Team decision on a waiting product, guarded by the version the reviewer looked at.</summary>
internal abstract class ProductReviewHandler<TCommand>(IProductRepository products, IListingsUnitOfWork unitOfWork) : ICommandHandler<TCommand>
    where TCommand : ICommand
{
    public async Task<Result> HandleAsync(TCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var (productId, expectedVersion) = Target(command);
        var product = await products.GetByIdAsync(new ProductId(productId), cancellationToken).ConfigureAwait(false);
        if (product is null)
        {
            return ListingErrors.ProductNotFound;
        }

        if (product.Version != expectedVersion)
        {
            return ListingErrors.StaleVersion;
        }

        var decided = Decide(product, command);
        if (decided.IsFailure)
        {
            return decided;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }

    protected abstract (Guid ProductId, uint ExpectedVersion) Target(TCommand command);

    protected abstract Result Decide(Product product, TCommand command);
}

internal sealed class ApproveProductHandler(IProductRepository products, IListingsUnitOfWork unitOfWork, IClock clock, ISupportedLanguages languages)
    : ProductReviewHandler<ApproveProductCommand>(products, unitOfWork)
{
    protected override (Guid ProductId, uint ExpectedVersion) Target(ApproveProductCommand command) => (command.ProductId, command.ExpectedVersion);

    protected override Result Decide(Product product, ApproveProductCommand command)
    {
        var final = ListingTexts.Translations(product.Content.SourceLanguage, command.Names, command.Descriptions, command.Features, languages);
        return final.IsFailure ? final.Error : product.Approve(final.Value, languages.All, command.ActorId, clock.UtcNow);
    }
}

internal sealed class RejectProductHandler(IProductRepository products, IListingsUnitOfWork unitOfWork, IClock clock)
    : ProductReviewHandler<RejectProductCommand>(products, unitOfWork)
{
    protected override (Guid ProductId, uint ExpectedVersion) Target(RejectProductCommand command) => (command.ProductId, command.ExpectedVersion);

    protected override Result Decide(Product product, RejectProductCommand command) =>
        product.Reject(command.ActorId, command.Reason, clock.UtcNow);
}

internal sealed class GetProductHandler(IProductRepository products, IStoredObjects files) : IQueryHandler<GetProductQuery, ProductDetailsResponse>
{
    public async Task<Result<ProductDetailsResponse>> HandleAsync(GetProductQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var product = await products.GetByIdAsync(new ProductId(query.ProductId), cancellationToken).ConfigureAwait(false);
        return product is null ? Result.Failure<ProductDetailsResponse>(ListingErrors.ProductNotFound) : ProductViews.Details(product, files.ReadUrls(ProductFiles.Keys(product)));
    }
}

internal sealed class GetMyProductHandler(IStoreDirectory stores, IProductRepository products, IStoredObjects files) : IQueryHandler<GetMyProductQuery, ProductDetailsResponse>
{
    public async Task<Result<ProductDetailsResponse>> HandleAsync(GetMyProductQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var scope = await MerchantScope.ProductAsync(stores, products, query.MerchantId, query.ProductId, cancellationToken).ConfigureAwait(false);
        return scope.IsFailure ? Result.Failure<ProductDetailsResponse>(scope.Error) : ProductViews.Details(scope.Value.Product, files.ReadUrls(ProductFiles.Keys(scope.Value.Product)));
    }
}

internal sealed class ListMyProductsHandler(IStoreDirectory stores, IProductQueries queries) : IQueryHandler<ListMyProductsQuery, PagedList<ProductListItem>>
{
    public async Task<Result<PagedList<ProductListItem>>> HandleAsync(ListMyProductsQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var store = await MerchantScope.StoreAsync(stores, query.MerchantId, cancellationToken).ConfigureAwait(false);
        if (store.IsFailure)
        {
            return Result.Failure<PagedList<ProductListItem>>(store.Error);
        }

        return await queries.ListForStoreAsync(store.Value.StoreId, query.State, new PageRequest(query.Page, query.PageSize), cancellationToken).ConfigureAwait(false);
    }
}

internal sealed class ListPendingProductsHandler(IProductQueries queries) : IQueryHandler<ListPendingProductsQuery, PagedList<ProductListItem>>
{
    public async Task<Result<PagedList<ProductListItem>>> HandleAsync(ListPendingProductsQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        return await queries.ListPendingAsync(new PageRequest(query.Page, query.PageSize), cancellationToken).ConfigureAwait(false);
    }
}

internal static class ProductViews
{
    public static ProductDetailsResponse Details(Product product, IReadOnlyDictionary<string, string>? urls = null) => new(
        product.Id.Value,
        product.StoreId,
        product.CategoryId.Value,
        product.Content.SourceLanguage.ToIsoCode(),
        ListingTexts.ToIso(product.Content.Name)!,
        ListingTexts.ToIso(product.Content.Description),
        product.Content.Features.Select(f => ListingTexts.ToIso(f)!).ToList(),
        product.Price.Amount,
        product.Price.Currency.Code,
        product.Barcode?.Value,
        product.Sku?.Value,
        product.TotalStock,
        product.Variants.Select(v => new VariantResponse(v.Id, v.Color, v.Size, v.Sku?.Value, v.Stock)).ToList(),
        product.Extras.Select(e => new ExtraResponse(e.Id, ListingTexts.ToIso(e.Name)!, e.Price.Amount, e.IsAvailable)).ToList(),
        product.Media.Select(m => new MediaResponse(m.FileKey, m.Kind == MediaKind.Panorama360 ? "panorama360" : "image", m.SortOrder, urls?.GetValueOrDefault(m.FileKey))).ToList(),
        product.Approval.State.ToString(),
        product.Approval.State == ApprovalState.Rejected ? product.Approval.LastReview?.Reason : null,
        product.IsArchived,
        product.Version);
}
