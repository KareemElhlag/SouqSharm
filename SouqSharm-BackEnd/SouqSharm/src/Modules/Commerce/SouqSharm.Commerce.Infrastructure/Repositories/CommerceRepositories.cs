using Microsoft.EntityFrameworkCore;
using SouqSharm.Commerce.Application.Abstractions;
using SouqSharm.Commerce.Domain.Carts;
using SouqSharm.Commerce.Domain.Orders;
using SouqSharm.Commerce.Infrastructure.Persistence;
using SouqSharm.SharedKernel.Infrastructure.Persistence;
using SouqSharm.SharedKernel.Paging;

namespace SouqSharm.Commerce.Infrastructure.Repositories;

internal sealed class CartRepository(CommerceDbContext context)
    : EfRepository<CommerceDbContext, Cart, CartId>(context), ICartRepository
{
    protected override IQueryable<Cart> QueryForLoad => Set.Include(c => c.Lines);

    public Task<Cart?> GetForCustomerAsync(Guid customerId, CartType type, CancellationToken cancellationToken = default) =>
        QueryForLoad.FirstOrDefaultAsync(c => c.CustomerId == customerId && c.Type == type, cancellationToken);
}

internal sealed class OrderRequestRepository(CommerceDbContext context)
    : EfRepository<CommerceDbContext, OrderRequest, OrderRequestId>(context), IOrderRequestRepository
{
    protected override IQueryable<OrderRequest> QueryForLoad => Set.Include(o => o.Lines).Include(o => o.StatusLog).AsSplitQuery();

    public async Task<IReadOnlyList<OrderRequest>> ListByIdempotencyKeyAsync(Guid customerId, string key, CancellationToken cancellationToken = default) =>
        await QueryForLoad.Where(o => o.CustomerId == customerId && o.IdempotencyKey == key).OrderBy(o => o.Number).ToListAsync(cancellationToken).ConfigureAwait(false);

    public async Task<IReadOnlyList<OrderRequest>> ListStaleAsync(DateTimeOffset createdBefore, int max, CancellationToken cancellationToken = default) =>
        await QueryForLoad.Where(o => o.Status == OrderStatus.Requested && o.CreatedAtUtc <= createdBefore)
            .OrderBy(o => o.CreatedAtUtc).Take(max).ToListAsync(cancellationToken).ConfigureAwait(false);

    public async Task<IReadOnlyList<OrderRequest>> ListUnreleasedAsync(int max, CancellationToken cancellationToken = default) =>
        await QueryForLoad.Where(o => !o.StockReleased).Take(max).ToListAsync(cancellationToken).ConfigureAwait(false);

    public async Task<IReadOnlyList<OrderRequest>> ListForHoldAsync(Guid? customerId, Guid? storeId, bool onHold, CancellationToken cancellationToken = default)
    {
        var query = Of(QueryForLoad, customerId, storeId);
        query = onHold
            ? query.Where(o => o.Status == OrderStatus.OnHold)
            : query.Where(o => o.Status == OrderStatus.Requested || o.Status == OrderStatus.Contacted || o.Status == OrderStatus.Paid);
        return await query.OrderBy(o => o.CreatedAtUtc).ToListAsync(cancellationToken).ConfigureAwait(false);
    }

    public Task<int> CountOpenAsync(Guid? customerId, Guid? storeId, CancellationToken cancellationToken = default) =>
        Of(Set.AsNoTracking(), customerId, storeId)
            .CountAsync(o => o.Status != OrderStatus.Delivered && o.Status != OrderStatus.Cancelled, cancellationToken);

    private static IQueryable<OrderRequest> Of(IQueryable<OrderRequest> query, Guid? customerId, Guid? storeId)
    {
        if (customerId is { } customer)
        {
            query = query.Where(o => o.CustomerId == customer);
        }

        if (storeId is { } store)
        {
            query = query.Where(o => o.StoreId == store);
        }

        return query;
    }
}

internal sealed class OrderNumberSequence(CommerceDbContext context) : IOrderNumberSequence
{
    public Task<long> NextAsync(CancellationToken cancellationToken = default) =>
        DbSequence.NextAsync(context, CommerceDbContext.SchemaName, CommerceDbContext.OrderNumberSequence, cancellationToken);
}

internal sealed class OrderQueries(CommerceDbContext context) : IOrderQueries
{
    public Task<PagedList<OrderListItem>> ListForCustomerAsync(Guid customerId, PageRequest page, CancellationToken cancellationToken = default) =>
        Page(context.Orders.Where(o => o.CustomerId == customerId), page, cancellationToken);

    public Task<PagedList<OrderListItem>> ListForStoreAsync(Guid storeId, string? status, PageRequest page, CancellationToken cancellationToken = default) =>
        Page(ByStatus(context.Orders.Where(o => o.StoreId == storeId), status), page, cancellationToken);

    public Task<PagedList<OrderListItem>> ListAsync(OrderFilter filter, PageRequest page, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);

        var query = ByStatus(context.Orders.AsQueryable(), filter.Status);
        if (filter.StoreId is { } storeId)
        {
            query = query.Where(o => o.StoreId == storeId);
        }

        if (!string.IsNullOrWhiteSpace(filter.Number))
        {
            var number = filter.Number.Trim().ToUpperInvariant();
            query = query.Where(o => o.Number == number);
        }

        if (filter.FromUtc is { } from)
        {
            query = query.Where(o => o.CreatedAtUtc >= from);
        }

        if (filter.ToUtc is { } to)
        {
            query = query.Where(o => o.CreatedAtUtc < to);
        }

        return Page(query, page, cancellationToken);
    }

    private static IQueryable<OrderRequest> ByStatus(IQueryable<OrderRequest> query, string? status) =>
        Enum.TryParse<OrderStatus>(status, ignoreCase: true, out var parsed) ? query.Where(o => o.Status == parsed) : query;

    private static Task<PagedList<OrderListItem>> Page(IQueryable<OrderRequest> query, PageRequest page, CancellationToken cancellationToken) =>
        query.AsNoTracking()
            .OrderByDescending(o => o.CreatedAtUtc)
            .Select(o => new OrderListItem(
                o.Id.Value,
                o.Number,
                o.StoreId,
                o.StoreNumber,
                o.CustomerId,
                o.CustomerName,
                o.Status.ToString(),
                o.Total.Amount,
                o.Currency.Code,
                o.CreatedAtUtc))
            .ToPagedListAsync(page, cancellationToken);
}
