using SouqSharm.Listings.Domain.Categories;
using SouqSharm.Listings.Domain.Products;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Paging;

namespace SouqSharm.Listings.Application.Abstractions;

/// <summary>The Listings module's unit of work (schema listings).</summary>
public interface IListingsUnitOfWork : IUnitOfWork;

public interface IProductRepository : IRepository<Product, ProductId>
{
    Task<IReadOnlyList<Product>> ListByIdsAsync(IReadOnlyCollection<ProductId> ids, CancellationToken cancellationToken = default);

    /// <summary>Products of one store whose own SKU or one of whose variant SKUs is in <paramref name="skus"/>.</summary>
    Task<IReadOnlyList<Product>> FindBySkusAsync(Guid storeId, IReadOnlyCollection<string> skus, CancellationToken cancellationToken = default);
}

public interface IProductCategoryRepository : IRepository<ProductCategory, ProductCategoryId>
{
    Task<IReadOnlyList<ProductCategory>> ListAsync(CancellationToken cancellationToken = default);
}

/// <summary>Read-only lists (projections straight from the database, no aggregates).</summary>
public interface IProductQueries
{
    /// <summary>The team's review queue: products waiting for approval, oldest first.</summary>
    Task<PagedList<ProductListItem>> ListPendingAsync(PageRequest page, CancellationToken cancellationToken = default);

    /// <summary>
    /// The team's list of every product, any state: <paramref name="state"/> is an approval state or "Archived" (null = all),
    /// optional store, category and search (lower case); newest first with the id as tie-breaker.
    /// </summary>
    Task<PagedList<ProductListItem>> ListAllAsync(string? state, Guid? storeId, Guid? categoryId, string? search, PageRequest page, CancellationToken cancellationToken = default);

    /// <summary>The merchant's products, optionally by approval state ("Pending", "Approved", "Rejected", "Archived").</summary>
    Task<PagedList<ProductListItem>> ListForStoreAsync(Guid storeId, string? state, PageRequest page, CancellationToken cancellationToken = default);

    /// <summary>Public catalog: approved, not archived products matching the filter.</summary>
    Task<PagedList<CatalogRow>> BrowseAsync(CatalogFilter filter, PageRequest page, CancellationToken cancellationToken = default);

    /// <summary>The stock log of one product, newest first.</summary>
    Task<PagedList<StockMovementItem>> StockMovementsAsync(ProductId productId, PageRequest page, CancellationToken cancellationToken = default);

    /// <summary>Whether the store has any product, archived ones included (its currency is then locked).</summary>
    Task<bool> AnyForStoreAsync(Guid storeId, CancellationToken cancellationToken = default);
}

public sealed record ProductListItem(
    Guid Id,
    Guid StoreId,
    string Name,
    decimal Price,
    string Currency,
    int TotalStock,
    string ApprovalState,
    bool IsArchived,
    DateTimeOffset SubmittedAtUtc,
    uint Version);

/// <summary>An external inventory system (ERP, POS…). Returns the current quantity per SKU for one store.</summary>
public interface IInventorySource
{
    /// <summary>Stable name used to pick the source and written as the stock log reference.</summary>
    string Name { get; }

    Task<IReadOnlyList<InventoryLevel>> ReadAsync(Guid storeId, CancellationToken cancellationToken = default);
}

public sealed record InventoryLevel(string Sku, int Quantity);

/// <param name="CategoryIds">The category and its sub-categories (empty = any).</param>
/// <param name="Search">Lower-case text matched against names in every language, SKU and barcode.</param>
/// <param name="Sort">"newest" (default), "price" or "-price".</param>
/// <param name="ExcludedStoreIds">Stores that cannot sell right now (from Stores): left out inside the query.</param>
public sealed record CatalogFilter(
    IReadOnlyCollection<ProductCategoryId> CategoryIds,
    Guid? StoreId,
    string? Search,
    decimal? MinPrice,
    decimal? MaxPrice,
    string? Sort,
    IReadOnlyCollection<Guid>? ExcludedStoreIds = null);

public sealed record CatalogRow(Guid Id, Guid StoreId, Guid CategoryId, ProductContent Content, decimal Price, string Currency, int Stock, string? ImageKey);

public sealed record StockMovementItem(Guid? VariantId, int Delta, int QuantityAfter, string Source, string? Reference, Guid? ActorId, DateTimeOffset AtUtc);
