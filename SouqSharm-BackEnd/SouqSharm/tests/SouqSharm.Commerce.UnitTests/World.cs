using SouqSharm.Commerce.Application.Abstractions;
using SouqSharm.Commerce.Application.Carts;
using SouqSharm.Commerce.Application.Checkout;
using SouqSharm.Commerce.Application.Orders;
using SouqSharm.Commerce.Domain.Carts;
using SouqSharm.Commerce.Domain.Orders;
using SouqSharm.Identity.Contracts;
using SouqSharm.Listings.Contracts;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Paging;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;
using SouqSharm.SharedServices.Contracts.Notifications;
using SouqSharm.Stores.Contracts;

namespace SouqSharm.Commerce.UnitTests;

/// <summary>In-memory versions of every port the Commerce handlers use.</summary>
internal sealed class World :
    IAccountDirectory, IStoreDirectory, IListingCatalog, IStockReservations,
    ICartRepository, IOrderRequestRepository, IOrderNumberSequence, ICommerceSettings, ICommerceUnitOfWork, IClock, INotificationService
{
    public static readonly DateTimeOffset Start = new(2026, 12, 3, 9, 0, 0, TimeSpan.Zero);

    private long _number = 100_000;

    public DateTimeOffset UtcNow { get; set; } = Start;

    public Dictionary<Guid, AccountInfo> Accounts { get; } = [];

    public Dictionary<Guid, StoreInfo> Stores { get; } = [];

    /// <summary>Product id → (store, price, stock, block).</summary>
    public Dictionary<Guid, (Guid Store, Money Price, int Stock, PurchaseBlock? Block)> Products { get; } = [];

    public List<Cart> Carts { get; } = [];

    public List<OrderRequest> Orders { get; } = [];

    public List<string> StockCalls { get; } = [];

    public Error? ReserveFailsFor { get; set; }

    public Guid Customer(AccountKind kind = AccountKind.Individual, AccountState state = AccountState.Active)
    {
        var id = Guid.NewGuid();
        Accounts[id] = new AccountInfo(id, kind, state, true, "Ahmed Ali", "ar");
        return id;
    }

    public Guid Store(string currency = "EGP")
    {
        var id = Guid.NewGuid();
        Stores[id] = new StoreInfo(id, "SS-" + Stores.Count.ToString(System.Globalization.CultureInfo.InvariantCulture), null, StoreState.Active, true, currency, false, Guid.NewGuid());
        return id;
    }

    public Guid Product(Guid store, decimal price, int stock = 10)
    {
        var id = Guid.NewGuid();
        var currency = Currency.FromCode(Stores[store].CurrencyCode).Value;
        Products[id] = (store, Money.Create(price, currency).Value, stock, null);
        return id;
    }

    public List<NotificationRequest> Sent { get; } = [];

    public CheckoutHandler Checkout() => new(this, this, this, this, this, this, this, this, this, this);

    public ChangeOrderStatusHandler ChangeStatus() => new(this, this, this, this);

    public ExpireStaleOrdersHandler Expire() => new(this, this, this, this, this);

    private readonly HashSet<(string Consumer, Guid EventId)> _processed = [];

    // INotificationService
    public Task<Result> NotifyAsync(NotificationRequest request, CancellationToken cancellationToken = default)
    {
        Sent.Add(request);
        return Task.FromResult(Result.Success());
    }

    /// <summary>Mirrors the real engine: the same (consumer, event) never sends twice.</summary>
    public Task<Result> NotifyOnceAsync(
        NotificationRequest request,
        string consumer,
        Guid eventId,
        CancellationToken cancellationToken = default)
    {
        if (_processed.Add((consumer, eventId)))
        {
            Sent.Add(request);
        }

        return Task.FromResult(Result.Success());
    }

    /// <summary>Delivers every order's raised events to the notification consumers, like the outbox dispatcher after commit (ADR-0014).</summary>
    public async Task DeliverNoticesAsync()
    {
        foreach (var order in Orders)
        {
            foreach (var domainEvent in order.DomainEvents.ToList())
            {
                Task? delivery = domainEvent switch
                {
                    OrderRequested e => new OrderRequestedNotificationHandler(this, this).HandleAsync(e, CancellationToken.None),
                    OrderStatusChanged e => new OrderStatusChangedNotificationHandler(this, this).HandleAsync(e, CancellationToken.None),
                    _ => null,
                };
                if (delivery is not null)
                {
                    await delivery;
                }
            }

            order.ClearDomainEvents();
        }
    }

    public AddToCartHandler AddToCart() => new(this, this, this, this, this);

    public GetCartHandler GetCart() => new(this, this);

    // IAccountDirectory
    public Task<AccountInfo?> FindAsync(Guid userId, CancellationToken cancellationToken = default) => Task.FromResult(Accounts.GetValueOrDefault(userId));

    // IStoreDirectory
    public Task<StoreInfo?> GetAsync(Guid storeId, CancellationToken cancellationToken = default) => Task.FromResult(Stores.GetValueOrDefault(storeId));

    public Task<StoreInfo?> GetByOwnerAsync(Guid userId, CancellationToken cancellationToken = default) => Task.FromResult(Stores.Values.FirstOrDefault(s => s.OwnerUserId == userId));

    public Task<IReadOnlyList<StoreInfo>> GetManyAsync(IReadOnlyCollection<Guid> storeIds, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<StoreInfo>>(Stores.Values.Where(s => storeIds.Contains(s.StoreId)).ToList());

    // IListingCatalog
    public Task<IReadOnlyList<PurchaseQuote>> QuoteAsync(IReadOnlyList<PurchaseLineRequest> lines, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<PurchaseQuote>>(lines.Select(line =>
        {
            if (!Products.TryGetValue(line.ProductId, out var p))
            {
                return new PurchaseQuote(line.ProductId, null, Guid.Empty, ListingKind.PhysicalProduct, null, null, [], null, 0, PurchaseBlock.NotFound);
            }

            var zero = Money.Zero(p.Price.Currency);
            var block = p.Block ?? (p.Stock < line.Quantity ? PurchaseBlock.OutOfStock : null);
            return new PurchaseQuote(line.ProductId, line.VariantId, p.Store, ListingKind.PhysicalProduct, LocalizedText.Create(LanguageCode.Arabic, "منتج").Value, null, [],
                new QuotedPrice(p.Price, zero, p.Price, zero), p.Stock, block);
        }).ToList());

    // IStockReservations
    public Task<Result> ReserveAsync(IReadOnlyList<StockReservationLine> lines, string reference, CancellationToken cancellationToken = default)
    {
        StockCalls.Add("reserve:" + reference);
        return Task.FromResult(ReserveFailsFor is not null && StockCalls.Count(c => c.StartsWith("reserve", StringComparison.Ordinal)) > 1
            ? Result.Failure(ReserveFailsFor)
            : Result.Success());
    }

    public Task<Result> ReleaseAsync(IReadOnlyList<StockReservationLine> lines, string reference, CancellationToken cancellationToken = default)
    {
        StockCalls.Add("release:" + reference);
        return Task.FromResult(Result.Success());
    }

    // ICartRepository
    public Task<Cart?> GetByIdAsync(CartId id, CancellationToken cancellationToken = default) => Task.FromResult(Carts.FirstOrDefault(c => c.Id == id));

    public void Add(Cart aggregate) => Carts.Add(aggregate);

    public void Remove(Cart aggregate) => Carts.Remove(aggregate);

    public Task<Cart?> GetForCustomerAsync(Guid customerId, CartType type, CancellationToken cancellationToken = default) =>
        Task.FromResult(Carts.FirstOrDefault(c => c.CustomerId == customerId && c.Type == type));

    // IOrderRequestRepository
    public Task<OrderRequest?> GetByIdAsync(OrderRequestId id, CancellationToken cancellationToken = default) => Task.FromResult(Orders.FirstOrDefault(o => o.Id == id));

    public void Add(OrderRequest aggregate) => Orders.Add(aggregate);

    public void Remove(OrderRequest aggregate) => Orders.Remove(aggregate);

    public Task<IReadOnlyList<OrderRequest>> ListByIdempotencyKeyAsync(Guid customerId, string key, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<OrderRequest>>(Orders.Where(o => o.CustomerId == customerId && o.IdempotencyKey == key).ToList());

    public Task<IReadOnlyList<OrderRequest>> ListStaleAsync(DateTimeOffset createdBefore, int max, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<OrderRequest>>(Orders.Where(o => o.Status == OrderStatus.Requested && o.CreatedAtUtc <= createdBefore).Take(max).ToList());

    public Task<IReadOnlyList<OrderRequest>> ListUnreleasedAsync(int max, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<OrderRequest>>(Orders.Where(o => !o.StockReleased).Take(max).ToList());

    public Task<IReadOnlyList<OrderRequest>> ListForHoldAsync(Guid? customerId, Guid? storeId, bool onHold, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<OrderRequest>>(Orders
            .Where(o => (customerId is null || o.CustomerId == customerId) && (storeId is null || o.StoreId == storeId))
            .Where(o => onHold ? o.Status == OrderStatus.OnHold : o.CanBeHeld)
            .ToList());

    public Task<int> CountOpenAsync(Guid? customerId, Guid? storeId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Orders.Count(o => (customerId is null || o.CustomerId == customerId) && (storeId is null || o.StoreId == storeId) && o.IsOpen));

    // IOrderNumberSequence
    public Task<long> NextAsync(CancellationToken cancellationToken = default) => Task.FromResult(++_number);

    // ICommerceSettings
    Task<CommerceSettings> ICommerceSettings.GetAsync(CancellationToken cancellationToken) =>
        Task.FromResult(new CommerceSettings("+20 100 000 0000", new Dictionary<string, string> { ["ar"] = "أنا {name} وعايز أدفع {orders}" }, TimeSpan.FromHours(48)));

    // ICommerceUnitOfWork
    public int Saves { get; private set; }

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        Saves++;
        return Task.FromResult(1);
    }

    public Task<TResult> ExecuteInTransactionAsync<TResult>(Func<CancellationToken, Task<TResult>> operation, TransactionOptions? options = null, CancellationToken cancellationToken = default) =>
        operation(cancellationToken);

    public void EnqueuePostCommitAction(Func<CancellationToken, Task> action)
    {
    }

    public Task LockForUpdateAsync<TEntity>(TEntity entity, TimeSpan? timeout = null, CancellationToken cancellationToken = default)
        where TEntity : class => Task.CompletedTask;

    public Task AcquireAdvisoryLockAsync(string key, TimeSpan? timeout = null, CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task ReloadAsync<TEntity>(TEntity entity, CancellationToken cancellationToken = default)
        where TEntity : class => Task.CompletedTask;
}
