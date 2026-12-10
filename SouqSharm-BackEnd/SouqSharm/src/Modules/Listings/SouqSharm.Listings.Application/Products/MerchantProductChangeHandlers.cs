using SouqSharm.Listings.Application.Abstractions;
using SouqSharm.Listings.Application.Common;
using SouqSharm.Listings.Domain.Products;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Messaging;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;
using SouqSharm.Stores.Contracts;

namespace SouqSharm.Listings.Application.Products;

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
