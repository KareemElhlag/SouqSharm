using SouqSharm.Listings.Application.Abstractions;
using SouqSharm.Listings.Application.Common;
using SouqSharm.Listings.Domain.Errors;
using SouqSharm.Listings.Domain.Products;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Messaging;
using SouqSharm.SharedKernel.Results;
using SouqSharm.Stores.Contracts;

namespace SouqSharm.Listings.Application.Stock;

/// <summary>
/// One stock line: a product (and variant) by id, or by SKU (files and integrations know SKUs, not ids).
/// <paramref name="Mode"/> Set = the counted quantity; Add = plus/minus.
/// </summary>
public sealed record StockLineInput(Guid? ProductId, Guid? VariantId, string? Sku, StockChangeMode Mode, int Quantity);

/// <summary>
/// THE stock command: manual edits, uploaded files and integrations all end here (decision: one entry point,
/// one log). For a merchant the store comes from <paramref name="MerchantId"/>'s link; an integration (no merchant)
/// passes <paramref name="StoreId"/>. All lines apply or none.
/// </summary>
public sealed record UpdateStockCommand(
    Guid? MerchantId,
    Guid? StoreId,
    StockSource Source,
    string? Reference,
    IReadOnlyList<StockLineInput> Lines) : ICommand<StockUpdateResult>;

public sealed record StockUpdateResult(int Lines, int ProductsChanged);

internal sealed class UpdateStockHandler(
    IStoreDirectory stores,
    IProductRepository products,
    IListingsUnitOfWork unitOfWork,
    IClock clock) : ICommandHandler<UpdateStockCommand, StockUpdateResult>
{
    public async Task<Result<StockUpdateResult>> HandleAsync(UpdateStockCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (command.Lines is not { Count: > 0 })
        {
            return ListingErrors.StockNoLines;
        }

        if (command.Source is StockSource.Order or StockSource.OrderCancelled)
        {
            // Orders use IStockReservations; they never come through the merchant/integration command.
            throw new ArgumentException("Order stock changes go through IStockReservations.", nameof(command));
        }

        Guid storeId;
        if (command.MerchantId is { } merchantId)
        {
            var store = await MerchantScope.StoreAsync(stores, merchantId, cancellationToken).ConfigureAwait(false);
            if (store.IsFailure)
            {
                return store.Error;
            }

            storeId = store.Value.StoreId;
        }
        else
        {
            storeId = command.StoreId ?? throw new ArgumentException("A store is required without a merchant.", nameof(command));
        }

        return await unitOfWork.ExecuteInTransactionAsync(
            async ct =>
            {
                var plan = await StockPlan.BuildAsync(products, storeId, command.Lines, ct).ConfigureAwait(false);
                if (plan.IsFailure)
                {
                    return Result.Failure<StockUpdateResult>(plan.Error);
                }

                var now = clock.UtcNow;
                var changed = 0;
                foreach (var (product, changes) in plan.Value.OrderBy(p => p.Product.Id.Value))
                {
                    await ProductLocks.LockAsync(unitOfWork, product, ct).ConfigureAwait(false);
                    var before = product.StockMovements.Count;
                    var applied = product.ApplyStock(changes, command.Source, command.Reference, command.MerchantId, now);
                    if (applied.IsFailure)
                    {
                        return Result.Failure<StockUpdateResult>(applied.Error);
                    }

                    changed += product.StockMovements.Count > before ? 1 : 0;
                }

                await unitOfWork.SaveChangesAsync(ct).ConfigureAwait(false);
                return Result.Success(new StockUpdateResult(command.Lines.Count, changed));
            },
            cancellationToken: cancellationToken).ConfigureAwait(false);
    }
}

/// <summary>Turns input lines (ids or SKUs) into changes per product of one store.</summary>
internal static class StockPlan
{
    public static async Task<Result<List<(Product Product, List<StockChange> Changes)>>> BuildAsync(
        IProductRepository products,
        Guid storeId,
        IReadOnlyList<StockLineInput> lines,
        CancellationToken cancellationToken)
    {
        var ids = lines.Where(l => l.ProductId is not null).Select(l => new ProductId(l.ProductId!.Value)).Distinct().ToList();
        var skus = lines.Where(l => l.ProductId is null && !string.IsNullOrWhiteSpace(l.Sku))
            .Select(l => l.Sku!.Trim().ToUpperInvariant())
            .Distinct(StringComparer.Ordinal)
            .ToList();

        var loaded = new Dictionary<ProductId, Product>();
        foreach (var product in await products.ListByIdsAsync(ids, cancellationToken).ConfigureAwait(false))
        {
            loaded[product.Id] = product;
        }

        if (skus.Count > 0)
        {
            foreach (var product in await products.FindBySkusAsync(storeId, skus, cancellationToken).ConfigureAwait(false))
            {
                loaded.TryAdd(product.Id, product);
            }
        }

        var plan = new List<(Product Product, List<StockChange> Changes)>();
        for (var i = 0; i < lines.Count; i++)
        {
            var line = lines[i];
            var target = Resolve(line, loaded.Values, storeId);
            if (target is null)
            {
                return ListingErrors.StockLineUnknown(i + 1);
            }

            var (product, variantId) = target.Value;
            var entry = plan.FindIndex(p => p.Product.Id == product.Id);
            if (entry < 0)
            {
                plan.Add((product, []));
                entry = plan.Count - 1;
            }

            plan[entry].Changes.Add(new StockChange(variantId, line.Mode, line.Quantity));
        }

        return plan;
    }

    private static (Product Product, Guid? VariantId)? Resolve(StockLineInput line, IEnumerable<Product> loaded, Guid storeId)
    {
        if (line.ProductId is { } productId)
        {
            var product = loaded.FirstOrDefault(p => p.Id.Value == productId && p.StoreId == storeId);
            return product is null ? null : (product, line.VariantId);
        }

        var sku = line.Sku?.Trim().ToUpperInvariant();
        if (string.IsNullOrEmpty(sku))
        {
            return null;
        }

        foreach (var product in loaded.Where(p => p.StoreId == storeId))
        {
            if (product.Sku?.Value == sku && !product.HasVariants)
            {
                return (product, null);
            }

            var variant = product.Variants.FirstOrDefault(v => v.Sku?.Value == sku);
            if (variant is not null)
            {
                return (product, variant.Id);
            }
        }

        return null;
    }
}
