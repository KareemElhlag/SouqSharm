using Microsoft.EntityFrameworkCore;
using SouqSharm.Listings.Application.Abstractions;
using SouqSharm.Listings.Application.Offers;
using SouqSharm.Listings.Domain.Categories;
using SouqSharm.Listings.Domain.Offers;
using SouqSharm.Listings.Domain.Products;
using SouqSharm.Listings.Infrastructure.Persistence;
using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Infrastructure.Persistence;
using SouqSharm.SharedKernel.Paging;
using SouqSharm.SharedKernel.Primitives;

namespace SouqSharm.Listings.Infrastructure.Repositories;

internal sealed class ProductRepository(ListingsDbContext context)
    : EfRepository<ListingsDbContext, Product, ProductId>(context), IProductRepository
{
    /// <summary>The stock log is not loaded: it is append-only and only grows.</summary>
    protected override IQueryable<Product> QueryForLoad => Set
        .Include(p => p.Variants)
        .Include(p => p.Extras)
        .AsSplitQuery();

    public async Task<IReadOnlyList<Product>> ListByIdsAsync(IReadOnlyCollection<ProductId> ids, CancellationToken cancellationToken = default) =>
        await QueryForLoad.Where(p => ids.Contains(p.Id)).ToListAsync(cancellationToken).ConfigureAwait(false);

    public async Task<IReadOnlyList<Product>> FindBySkusAsync(Guid storeId, IReadOnlyCollection<string> skus, CancellationToken cancellationToken = default)
    {
        var codes = skus.Select(Sku.Create).Where(r => r.IsSuccess).Select(r => r.Value).ToList();
        return await QueryForLoad
            .Where(p => p.StoreId == storeId && (codes.Contains(p.Sku!) || p.Variants.Any(v => codes.Contains(v.Sku!))))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }
}

internal sealed class ProductCategoryRepository(ListingsDbContext context)
    : EfRepository<ListingsDbContext, ProductCategory, ProductCategoryId>(context), IProductCategoryRepository
{
    public async Task<IReadOnlyList<ProductCategory>> ListAsync(CancellationToken cancellationToken = default) =>
        await Set.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);
}

internal sealed class ProductOfferRepository(ListingsDbContext context)
    : EfRepository<ListingsDbContext, ProductOffer, ProductOfferId>(context), IProductOfferRepository
{
    public async Task<IReadOnlyList<ProductOffer>> ListOpenForProductAsync(ProductId productId, CancellationToken cancellationToken = default) =>
        await Set.Where(o => o.ProductId == productId && !o.IsCancelled).ToListAsync(cancellationToken).ConfigureAwait(false);

    public async Task<IReadOnlyList<ProductOffer>> ListActiveAsync(IReadOnlyCollection<ProductId> productIds, DateTimeOffset now, CancellationToken cancellationToken = default) =>
        await Set.Where(o => productIds.Contains(o.ProductId)
                && !o.IsCancelled
                && o.Approval.State == ApprovalState.Approved
                && o.StartsAtUtc <= now
                && o.EndsAtUtc > now)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
}

/// <summary>Lists straight from the tables (no tracking).</summary>
internal sealed class ProductQueries(ListingsDbContext context) : IProductQueries
{
    public Task<PagedList<ProductListItem>> ListPendingAsync(PageRequest page, CancellationToken cancellationToken = default) =>
        PageAsync(context.Products.Where(p => !p.IsArchived && p.Approval.State == ApprovalState.Pending).OrderBy(p => p.Approval.SubmittedAtUtc), page, cancellationToken);

    public Task<PagedList<ProductListItem>> ListAllAsync(string? state, Guid? storeId, Guid? categoryId, string? search, PageRequest page, CancellationToken cancellationToken = default)
    {
        var query = context.Products.AsQueryable();
        if (string.Equals(state, "Archived", StringComparison.OrdinalIgnoreCase))
        {
            query = query.Where(p => p.IsArchived);
        }
        else if (Enum.TryParse<ApprovalState>(state, ignoreCase: true, out var approval))
        {
            query = query.Where(p => !p.IsArchived && p.Approval.State == approval);
        }

        if (storeId is { } store)
        {
            query = query.Where(p => p.StoreId == store);
        }

        if (categoryId is { } category)
        {
            var id = new ProductCategoryId(category);
            query = query.Where(p => p.CategoryId == id);
        }

        if (!string.IsNullOrEmpty(search))
        {
            var pattern = SearchText.ContainsPattern(search);
            query = query.Where(p => EF.Functions.Like(p.SearchText, pattern));
        }

        return PageAsync(query.StableOrder(p => p.CreatedAtUtc, p => p.Id), page, cancellationToken);
    }

    public Task<PagedList<ProductListItem>> ListForStoreAsync(Guid storeId, string? state, PageRequest page, CancellationToken cancellationToken = default)
    {
        var query = context.Products.Where(p => p.StoreId == storeId);
        if (string.Equals(state, "Archived", StringComparison.OrdinalIgnoreCase))
        {
            query = query.Where(p => p.IsArchived);
        }
        else if (Enum.TryParse<ApprovalState>(state, ignoreCase: true, out var approval))
        {
            query = query.Where(p => !p.IsArchived && p.Approval.State == approval);
        }

        return PageAsync(query.OrderByDescending(p => p.CreatedAtUtc), page, cancellationToken);
    }

    public async Task<PagedList<CatalogRow>> BrowseAsync(CatalogFilter filter, PageRequest page, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        var query = context.Products.AsNoTracking().Where(p => !p.IsArchived && p.Approval.State == ApprovalState.Approved);
        if (filter.CategoryIds.Count > 0)
        {
            query = query.Where(p => filter.CategoryIds.Contains(p.CategoryId));
        }

        if (filter.StoreId is { } storeId)
        {
            query = query.Where(p => p.StoreId == storeId);
        }

        if (filter.ExcludedStoreIds is { Count: > 0 } excluded)
        {
            var blocked = excluded.ToList();
            query = query.Where(p => !blocked.Contains(p.StoreId));
        }

        if (!string.IsNullOrEmpty(filter.Search))
        {
            var pattern = "%" + filter.Search.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("%", "\\%", StringComparison.Ordinal).Replace("_", "\\_", StringComparison.Ordinal) + "%";
            query = query.Where(p => EF.Functions.Like(p.SearchText, pattern));
        }

        if (filter.MinPrice is { } min)
        {
            query = query.Where(p => p.Price.Amount >= min);
        }

        if (filter.MaxPrice is { } max)
        {
            query = query.Where(p => p.Price.Amount <= max);
        }

        query = filter.Sort switch
        {
            "price" => query.OrderBy(p => p.Price.Amount).ThenBy(p => p.Id),
            "-price" => query.OrderByDescending(p => p.Price.Amount).ThenBy(p => p.Id),
            _ => query.OrderByDescending(p => p.Approval.SubmittedAtUtc).ThenBy(p => p.Id),
        };

        var rows = await query
            .Select(p => new
            {
                p.Id,
                p.StoreId,
                p.CategoryId,
                p.Content,
                p.Price.Amount,
                p.Price.Currency,
                Stock = p.Variants.Any() ? p.Variants.Sum(v => v.Stock) : p.BaseStock,
                Media = EF.Property<List<MediaItem>>(p, "_media"),
            })
            .ToPagedListAsync(page, cancellationToken)
            .ConfigureAwait(false);

        return rows.Map(r => new CatalogRow(
            r.Id.Value,
            r.StoreId,
            r.CategoryId.Value,
            r.Content,
            r.Amount,
            r.Currency.Code,
            r.Stock,
            r.Media.Where(m => m.Kind == MediaKind.Image).OrderBy(m => m.SortOrder).Select(m => m.FileKey).FirstOrDefault()));
    }

    public async Task<PagedList<StockMovementItem>> StockMovementsAsync(ProductId productId, PageRequest page, CancellationToken cancellationToken = default)
    {
        var rows = await context.Products.AsNoTracking()
            .Where(p => p.Id == productId)
            .SelectMany(p => p.StockMovements)
            .OrderByDescending(m => m.AtUtc)
            .Select(m => new { m.VariantId, m.Delta, m.QuantityAfter, m.Source, m.Reference, m.ActorId, m.AtUtc })
            .ToPagedListAsync(page, cancellationToken)
            .ConfigureAwait(false);

        return rows.Map(m => new StockMovementItem(m.VariantId, m.Delta, m.QuantityAfter, m.Source.ToString(), m.Reference, m.ActorId, m.AtUtc));
    }

    public Task<bool> AnyForStoreAsync(Guid storeId, CancellationToken cancellationToken = default) =>
        context.Products.AnyAsync(p => p.StoreId == storeId, cancellationToken);

    private static async Task<PagedList<ProductListItem>> PageAsync(IQueryable<Product> query, PageRequest page, CancellationToken cancellationToken)
    {
        var rows = await query.AsNoTracking()
            .Select(p => new
            {
                p.Id,
                p.StoreId,
                p.Content,
                p.Price.Amount,
                p.Price.Currency,
                Stock = p.Variants.Any() ? p.Variants.Sum(v => v.Stock) : p.BaseStock,
                p.Approval.State,
                p.IsArchived,
                p.Approval.SubmittedAtUtc,
                p.Version,
            })
            .ToPagedListAsync(page, cancellationToken)
            .ConfigureAwait(false);

        return rows.Map(r => new ProductListItem(
            r.Id.Value,
            r.StoreId,
            r.Content.Name.Get(r.Content.SourceLanguage),
            r.Amount,
            r.Currency.Code,
            r.Stock,
            r.State.ToString(),
            r.IsArchived,
            r.SubmittedAtUtc,
            r.Version));
    }
}

/// <summary>The offers section: running offers on approved, live products, soonest ending first.</summary>
internal sealed class OfferQueries(ListingsDbContext context) : IOfferQueries
{
    public Task<PagedList<OfferListItem>> ListForStoreAsync(Guid storeId, PageRequest page, CancellationToken cancellationToken = default) =>
        OffersAsync(context.Offers.Where(o => o.StoreId == storeId).OrderByDescending(o => o.Approval.SubmittedAtUtc), page, cancellationToken);

    public Task<PagedList<OfferListItem>> ListAllAsync(string? state, Guid? storeId, Guid? productId, PageRequest page, CancellationToken cancellationToken = default)
    {
        var offers = context.Offers.AsQueryable();
        if (string.Equals(state, "Cancelled", StringComparison.OrdinalIgnoreCase))
        {
            offers = offers.Where(o => o.IsCancelled);
        }
        else if (Enum.TryParse<ApprovalState>(state, ignoreCase: true, out var approval))
        {
            offers = offers.Where(o => !o.IsCancelled && o.Approval.State == approval);
        }

        if (storeId is { } store)
        {
            offers = offers.Where(o => o.StoreId == store);
        }

        if (productId is { } product)
        {
            var id = new ProductId(product);
            offers = offers.Where(o => o.ProductId == id);
        }

        return OffersAsync(offers.StableOrder(o => o.Approval.SubmittedAtUtc, o => o.Id), page, cancellationToken);
    }

    public Task<PagedList<OfferListItem>> ListPendingAsync(PageRequest page, CancellationToken cancellationToken = default) =>
        OffersAsync(context.Offers.Where(o => !o.IsCancelled && o.Approval.State == ApprovalState.Pending).OrderBy(o => o.Approval.SubmittedAtUtc), page, cancellationToken);

    private static async Task<PagedList<OfferListItem>> OffersAsync(IQueryable<ProductOffer> offers, PageRequest page, CancellationToken cancellationToken)
    {
        var rows = await offers.AsNoTracking().ToPagedListAsync(page, cancellationToken).ConfigureAwait(false);
        return rows.Map(o => new OfferListItem(
            o.Id.Value,
            o.ProductId.Value,
            o.StoreId,
            o.Kind.ToString(),
            o.Value,
            o.StartsAtUtc,
            o.EndsAtUtc,
            o.Approval.State.ToString(),
            o.Approval.State == ApprovalState.Rejected ? o.Approval.LastReview?.Reason : null,
            o.IsCancelled,
            o.Version));
    }

    public async Task<PagedList<ActiveOfferItem>> ListActiveAsync(DateTimeOffset now, Guid? categoryId, IReadOnlyCollection<Guid> excludedStoreIds, PageRequest page, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(excludedStoreIds);

        var blocked = excludedStoreIds.ToList();
        var products = context.Products.AsNoTracking().Where(p => !p.IsArchived && p.Approval.State == ApprovalState.Approved && !blocked.Contains(p.StoreId));
        if (categoryId is { } id)
        {
            var category = new ProductCategoryId(id);
            products = products.Where(p => p.CategoryId == category);
        }

        var query = context.Offers.AsNoTracking()
            .Where(o => !o.IsCancelled && o.Approval.State == ApprovalState.Approved && o.StartsAtUtc <= now && o.EndsAtUtc > now)
            .Join(products, o => o.ProductId, p => p.Id, (o, p) => new { Offer = o, p.StoreId, p.Content, p.Price.Amount, p.Price.Currency, Media = EF.Property<List<MediaItem>>(p, "_media") })
            .OrderBy(x => x.Offer.EndsAtUtc);

        var rows = await query.ToPagedListAsync(page, cancellationToken).ConfigureAwait(false);
        return rows.Map(r =>
        {
            var price = Money.Create(r.Amount, r.Currency).Value;
            var discount = r.Offer.DiscountOn(price);
            return new ActiveOfferItem(
                r.Offer.Id.Value,
                r.Offer.ProductId.Value,
                r.StoreId,
                r.Content.Name.Values.ToDictionary(p => p.Key.ToIsoCode(), p => p.Value),
                r.Media.Where(m => m.Kind == MediaKind.Image).OrderBy(m => m.SortOrder).Select(m => m.FileKey).FirstOrDefault(),
                price.Amount,
                discount.Amount,
                price.Amount - discount.Amount,
                price.Currency.Code,
                r.Offer.Kind.ToString(),
                r.Offer.Value,
                r.Offer.EndsAtUtc);
        });
    }
}
