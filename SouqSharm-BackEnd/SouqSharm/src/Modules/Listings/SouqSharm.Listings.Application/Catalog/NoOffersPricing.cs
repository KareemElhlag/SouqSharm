using SouqSharm.Listings.Domain.Products;
using SouqSharm.SharedKernel.Primitives;

namespace SouqSharm.Listings.Application.Catalog;

/// <summary>Placeholder until offers exist: nothing is discounted.</summary>
internal sealed class NoOffersPricing : IProductPricing
{
    public Task<IReadOnlyDictionary<ProductId, Money>> DiscountsAsync(IReadOnlyList<Product> products, DateTimeOffset now, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyDictionary<ProductId, Money>>(new Dictionary<ProductId, Money>());
}
