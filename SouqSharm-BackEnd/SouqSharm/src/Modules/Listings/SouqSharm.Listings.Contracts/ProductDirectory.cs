namespace SouqSharm.Listings.Contracts;

/// <summary>What another module may know about a product (Reviews checks the target).</summary>
public sealed record ProductInfo(Guid ProductId, Guid StoreId, bool IsVisible);

public interface IProductDirectory
{
    Task<ProductInfo?> GetAsync(Guid productId, CancellationToken cancellationToken = default);
}
