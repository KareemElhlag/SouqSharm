using SouqSharm.Commerce.Domain.Carts;
using SouqSharm.Commerce.Domain.Orders;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Paging;

namespace SouqSharm.Commerce.Application.Abstractions;

/// <summary>The Commerce module's unit of work (schema commerce).</summary>
public interface ICommerceUnitOfWork : IUnitOfWork;

public interface ICartRepository : IRepository<Cart, CartId>
{
    Task<Cart?> GetForCustomerAsync(Guid customerId, CartType type, CancellationToken cancellationToken = default);
}

public interface IOrderRequestRepository : IRepository<OrderRequest, OrderRequestId>
{
    /// <summary>The requests created by one checkout call (same customer, same Idempotency-Key).</summary>
    Task<IReadOnlyList<OrderRequest>> ListByIdempotencyKeyAsync(Guid customerId, string key, CancellationToken cancellationToken = default);

    /// <summary>Still Requested and created before <paramref name="createdBefore"/> (Q9 expiry).</summary>
    Task<IReadOnlyList<OrderRequest>> ListStaleAsync(DateTimeOffset createdBefore, int max, CancellationToken cancellationToken = default);

    /// <summary>Cancelled requests whose stock was not given back yet (retry).</summary>
    Task<IReadOnlyList<OrderRequest>> ListUnreleasedAsync(int max, CancellationToken cancellationToken = default);

    /// <summary>
    /// A customer's requests (<paramref name="customerId"/>) or a store's (<paramref name="storeId"/>): the ones that can be
    /// put on hold (Requested, Contacted, Paid), or the ones on hold when <paramref name="onHold"/> is true.
    /// </summary>
    Task<IReadOnlyList<OrderRequest>> ListForHoldAsync(Guid? customerId, Guid? storeId, bool onHold, CancellationToken cancellationToken = default);

    /// <summary>Requests not delivered and not cancelled (on hold included) of a customer or a store.</summary>
    Task<int> CountOpenAsync(Guid? customerId, Guid? storeId, CancellationToken cancellationToken = default);
}

/// <summary>Next purchase request number from a database sequence.</summary>
public interface IOrderNumberSequence
{
    Task<long> NextAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Commerce settings (team WhatsApp number, message template per language, expiry). From the settings store (S2)
/// once it exists; from configuration until then.
/// </summary>
public interface ICommerceSettings
{
    Task<CommerceSettings> GetAsync(CancellationToken cancellationToken = default);
}

/// <param name="WhatsAppNumber">International number, digits only (wa.me format).</param>
/// <param name="MessageTemplates">iso language → text with {name} and {orders}.</param>
/// <param name="RequestedExpiry">Requested longer than this is cancelled by the system (Q9, default 48 h).</param>
public sealed record CommerceSettings(string WhatsAppNumber, IReadOnlyDictionary<string, string> MessageTemplates, TimeSpan RequestedExpiry);

public interface IOrderQueries
{
    Task<PagedList<OrderListItem>> ListForCustomerAsync(Guid customerId, PageRequest page, CancellationToken cancellationToken = default);

    Task<PagedList<OrderListItem>> ListForStoreAsync(Guid storeId, string? status, PageRequest page, CancellationToken cancellationToken = default);

    /// <summary>Team list: by status, store, number, from/to date.</summary>
    Task<PagedList<OrderListItem>> ListAsync(OrderFilter filter, PageRequest page, CancellationToken cancellationToken = default);
}

public sealed record OrderFilter(string? Status, Guid? StoreId, string? Number, DateTimeOffset? FromUtc, DateTimeOffset? ToUtc);

public sealed record OrderListItem(
    Guid Id,
    string Number,
    Guid StoreId,
    string StoreNumber,
    Guid CustomerId,
    string CustomerName,
    string Status,
    decimal Total,
    string Currency,
    DateTimeOffset CreatedAtUtc);
