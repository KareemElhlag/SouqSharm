using SouqSharm.Listings.Application.Abstractions;
using SouqSharm.Listings.Contracts;
using SouqSharm.Listings.Domain.Products;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.Stores.Contracts;

namespace SouqSharm.Listings.Application.Catalog;

/// <summary>
/// <see cref="IListingCatalog"/>: current price, offer and availability of each requested line. A line is buyable when
/// the product is visible, its store can sell products, the variant/extras fit and enough stock is left (Q14).
/// </summary>
public sealed class ListingCatalog(
    IProductRepository products,
    IStoreDirectory stores,
    IProductPricing pricing,
    IClock clock) : IListingCatalog
{
    public async Task<IReadOnlyList<PurchaseQuote>> QuoteAsync(IReadOnlyList<PurchaseLineRequest> lines, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(lines);

        var ids = lines.Select(l => new ProductId(l.ProductId)).Distinct().ToList();
        var found = (await products.ListByIdsAsync(ids, cancellationToken).ConfigureAwait(false)).ToDictionary(p => p.Id.Value);
        var storeInfos = (await stores.GetManyAsync(found.Values.Select(p => p.StoreId).Distinct().ToList(), cancellationToken).ConfigureAwait(false))
            .ToDictionary(s => s.StoreId);
        var discounts = await pricing.DiscountsAsync(found.Values.ToList(), clock.UtcNow, cancellationToken).ConfigureAwait(false);

        return lines.Select(line => Quote(line, found, storeInfos, discounts)).ToList();
    }

    private static PurchaseQuote Quote(
        PurchaseLineRequest line,
        Dictionary<Guid, Product> found,
        Dictionary<Guid, StoreInfo> storeInfos,
        IReadOnlyDictionary<ProductId, Money> discounts)
    {
        if (!found.TryGetValue(line.ProductId, out var product))
        {
            return new PurchaseQuote(line.ProductId, line.VariantId, Guid.Empty, ListingKind.PhysicalProduct, null, null, [], null, 0, PurchaseBlock.NotFound);
        }

        var variant = line.VariantId is { } variantId ? product.Variants.FirstOrDefault(v => v.Id == variantId) : null;
        var extras = (line.ExtraIds ?? []).Distinct()
            .Select(id => product.Extras.FirstOrDefault(e => e.Id == id))
            .ToList();
        var chosen = extras.OfType<ProductExtra>().Where(e => e.IsAvailable).ToList();

        var discount = discounts.GetValueOrDefault(product.Id) ?? Money.Zero(product.Price.Currency);
        var unit = product.Price.Subtract(discount).Value;
        var extrasPrice = chosen.Aggregate(Money.Zero(product.Price.Currency), (sum, e) => sum.Add(e.Price).Value);
        var price = new QuotedPrice(product.Price, discount, unit, extrasPrice);
        var available = product.AvailableFor(line.VariantId) ?? 0;

        PurchaseBlock? block = null;
        if (!product.IsVisible)
        {
            block = PurchaseBlock.NotVisible;
        }
        else if (!storeInfos.TryGetValue(product.StoreId, out var store) || !store.CanSellProducts)
        {
            block = PurchaseBlock.StoreUnavailable;
        }
        else if (product.HasVariants && line.VariantId is null)
        {
            block = PurchaseBlock.VariantRequired;
        }
        else if (line.VariantId is not null && variant is null)
        {
            block = PurchaseBlock.VariantNotFound;
        }
        else if (chosen.Count != extras.Count)
        {
            block = PurchaseBlock.ExtraUnavailable;
        }
        else if (available < Math.Max(1, line.Quantity))
        {
            block = PurchaseBlock.OutOfStock;
        }

        return new PurchaseQuote(
            product.Id.Value,
            variant?.Id,
            product.StoreId,
            ListingKind.PhysicalProduct,
            product.Content.Name,
            variant?.Label,
            chosen.Select(e => new QuotedExtra(e.Id, e.Name, e.Price)).ToList(),
            price,
            available,
            block);
    }
}

/// <summary>What running offers take off each product right now (Offers plug in here).</summary>
public interface IProductPricing
{
    Task<IReadOnlyDictionary<ProductId, Money>> DiscountsAsync(IReadOnlyList<Product> products, DateTimeOffset now, CancellationToken cancellationToken = default);
}
