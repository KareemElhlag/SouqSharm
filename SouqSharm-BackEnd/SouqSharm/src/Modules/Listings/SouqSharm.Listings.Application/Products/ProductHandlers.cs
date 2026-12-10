using SouqSharm.Listings.Application.Abstractions;
using SouqSharm.Listings.Application.Common;
using SouqSharm.Listings.Domain.Errors;
using SouqSharm.Listings.Domain.Products;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Messaging;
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
