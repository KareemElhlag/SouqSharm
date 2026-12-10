using SouqSharm.Listings.Application.Abstractions;
using SouqSharm.Listings.Application.Common;
using SouqSharm.Listings.Domain.Offers;
using SouqSharm.Listings.Domain.Categories;
using SouqSharm.Listings.Domain.Products;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;
using SouqSharm.SharedServices.Contracts.Notifications;
using SouqSharm.SharedServices.Contracts.Storage;
using SouqSharm.Stores.Contracts;

namespace SouqSharm.Listings.UnitTests;

internal sealed class FakeClock : IClock
{
    public DateTimeOffset UtcNow { get; set; } = Data.Now;
}

internal sealed class FakeProducts : IProductRepository
{
    public List<Product> Items { get; } = [];

    public Task<Product?> GetByIdAsync(ProductId id, CancellationToken cancellationToken = default) => Task.FromResult(Items.FirstOrDefault(p => p.Id == id));

    public void Add(Product aggregate) => Items.Add(aggregate);

    public void Remove(Product aggregate) => Items.Remove(aggregate);

    public Task<IReadOnlyList<Product>> ListByIdsAsync(IReadOnlyCollection<ProductId> ids, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Product>>(Items.Where(p => ids.Contains(p.Id)).ToList());

    public Task<IReadOnlyList<Product>> FindBySkusAsync(Guid storeId, IReadOnlyCollection<string> skus, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Product>>(Items
            .Where(p => p.StoreId == storeId && (skus.Contains(p.Sku?.Value ?? string.Empty) || p.Variants.Any(v => skus.Contains(v.Sku?.Value ?? string.Empty))))
            .ToList());
}

internal sealed class FakeCategories : IProductCategoryRepository
{
    public List<ProductCategory> Items { get; } = [];

    public Task<ProductCategory?> GetByIdAsync(ProductCategoryId id, CancellationToken cancellationToken = default) => Task.FromResult(Items.FirstOrDefault(c => c.Id == id));

    public void Add(ProductCategory aggregate) => Items.Add(aggregate);

    public void Remove(ProductCategory aggregate) => Items.Remove(aggregate);

    public Task<IReadOnlyList<ProductCategory>> ListAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<ProductCategory>>(Items.ToList());
}

/// <summary>Stores that cannot sell (from the Stores module).</summary>
internal sealed class FakeSellingIndex(params Guid[] cannotSell) : IStoreSellingIndex
{
    public Task<IReadOnlyCollection<Guid>> ListStoresThatCannotSellAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyCollection<Guid>>(cannotSell);

    public Task<IReadOnlyCollection<Guid>> ListStoresThatCannotPublishAsync(PublishCapabilities capability, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyCollection<Guid>>(cannotSell);
}

/// <summary>The storage as seen by Listings: uploads per owner, claims and releases.</summary>
internal sealed class FakeFiles : IStoredObjects
{
    public Dictionary<string, Guid> Uploads { get; } = [];

    public List<string> Claimed { get; } = [];

    public List<string> Released { get; } = [];

    public string Upload(Guid owner, string key)
    {
        Uploads[key] = owner;
        return key;
    }

    public Task<Result> ClaimAsync(string key, Guid ownerId, string purpose, CancellationToken cancellationToken = default)
    {
        if (!Uploads.TryGetValue(key, out var owner) || owner != ownerId)
        {
            return Task.FromResult(Result.Failure(new Error("STG.File.NotOwner")));
        }

        Claimed.Add(key);
        return Task.FromResult(Result.Success());
    }

    public Task ReleaseAsync(IReadOnlyCollection<string> keys, CancellationToken cancellationToken = default)
    {
        Released.AddRange(keys);
        return Task.CompletedTask;
    }

    public IReadOnlyDictionary<string, string> ReadUrls(IReadOnlyCollection<string> keys) =>
        keys.ToDictionary(k => k, k => "/files/" + k, StringComparer.Ordinal);
}

internal sealed class FakeUnitOfWork : IListingsUnitOfWork
{
    public int Saves { get; private set; }

    public int Locks { get; private set; }

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        Saves++;
        return Task.FromResult(1);
    }

    public Task<TResult> ExecuteInTransactionAsync<TResult>(Func<CancellationToken, Task<TResult>> operation, TransactionOptions? options = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(operation);
        return operation(cancellationToken);
    }

    public void EnqueuePostCommitAction(Func<CancellationToken, Task> action)
    {
    }

    public Task LockForUpdateAsync<TEntity>(TEntity entity, TimeSpan? timeout = null, CancellationToken cancellationToken = default)
        where TEntity : class
    {
        Locks++;
        return Task.CompletedTask;
    }

    public Task AcquireAdvisoryLockAsync(string key, TimeSpan? timeout = null, CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task ReloadAsync<TEntity>(TEntity entity, CancellationToken cancellationToken = default)
        where TEntity : class => Task.CompletedTask;
}

internal sealed class FakeStores : IStoreDirectory
{
    public List<StoreInfo> Items { get; } = [];

    public Task<StoreInfo?> GetAsync(Guid storeId, CancellationToken cancellationToken = default) => Task.FromResult(Items.FirstOrDefault(s => s.StoreId == storeId));

    public Task<StoreInfo?> GetByOwnerAsync(Guid userId, CancellationToken cancellationToken = default) => Task.FromResult(Items.FirstOrDefault(s => s.OwnerUserId == userId));

    public Task<IReadOnlyList<StoreInfo>> GetManyAsync(IReadOnlyCollection<Guid> storeIds, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<StoreInfo>>(Items.Where(s => storeIds.Contains(s.StoreId)).ToList());

    public StoreInfo Add(Guid ownerId, bool canSell = true, bool allows360 = false, Guid? storeId = null)
    {
        var store = new StoreInfo(storeId ?? Data.StoreId, "SS-100001", null, canSell ? StoreState.Active : StoreState.Suspended, canSell, "EGP", allows360, ownerId);
        Items.Add(store);
        return store;
    }
}

internal static class Data
{
    public static readonly DateTimeOffset Now = new(2026, 12, 3, 9, 0, 0, TimeSpan.Zero);
    public static readonly Guid StoreId = Guid.Parse("0197b000-0000-7000-8000-0000000000c1");
    public static readonly Guid Merchant = Guid.Parse("0197b000-0000-7000-8000-0000000000c2");
    public static readonly Guid Staff = Guid.Parse("0197b000-0000-7000-8000-0000000000c3");

    public static LocalizedText Ar(string text) => LocalizedText.Create(LanguageCode.Arabic, text).Value;

    public static LocalizedText All(string text) => LocalizedText.Create(new Dictionary<LanguageCode, string>
    {
        [LanguageCode.Arabic] = text + " ar",
        [LanguageCode.English] = text + " en",
        [LanguageCode.Russian] = text + " ru",
    }).Value;

    public static Money Egp(decimal amount) => Money.Create(amount, Currency.EGP).Value;

    public static ProductContent Content(string name = "تيشيرت") =>
        ProductContent.Create(LanguageCode.Arabic, Ar(name), Ar("قطن"), [Ar("مقاس واسع")]).Value;

    public static ProductContent FullContent(string name = "Shirt") =>
        ProductContent.Create(LanguageCode.Arabic, All(name), All("cotton"), [All("wide")]).Value;

    public static ProductCategory Category() => ProductCategory.Create("clothes", Ar("ملابس"), null, Now).Value;

    /// <summary>A pending product of <see cref="StoreId"/>.</summary>
    public static Product Pending(decimal price = 100, string? sku = null) =>
        Product.Create(StoreId, ProductCategoryId.New(), Content(), Egp(price), null, sku is null ? null : Sku.Create(sku).Value, Merchant, Now).Value;

    /// <summary>An approved product with base stock <paramref name="stock"/>, events cleared.</summary>
    public static Product Approved(int stock = 5, decimal price = 100, string? sku = null)
    {
        var product = Pending(price, sku);
        if (stock > 0)
        {
            product.ApplyStock([new StockChange(null, StockChangeMode.Set, stock)], StockSource.Manual, null, Merchant, Now);
        }

        product.Approve(FullContent(), LanguageCode.Defaults, Staff, Now);
        product.ClearDomainEvents();
        return product;
    }
}

internal sealed class FakeNotifications : INotificationService
{
    public List<NotificationRequest> Sent { get; } = [];

    private readonly HashSet<(string Consumer, Guid EventId)> _processed = [];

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
}

/// <summary>Delivers raised events to the notification consumers, like the outbox dispatcher after commit (ADR-0014).</summary>
internal static class NoticeDelivery
{
    public static async Task DeliverAsync(
        FakeNotifications notifications,
        FakeStores stores,
        FakeProducts products,
        FakeOffers offers,
        params SouqSharm.SharedKernel.Domain.IHasDomainEvents[] aggregates)
    {
        foreach (var aggregate in aggregates)
        {
            foreach (var domainEvent in aggregate.DomainEvents.ToList())
            {
                Task? delivery = domainEvent switch
                {
                    ProductApproved e => new ProductApprovedNotificationHandler(notifications, stores, products).HandleAsync(e, CancellationToken.None),
                    ProductRejected e => new ProductRejectedNotificationHandler(notifications, stores, products).HandleAsync(e, CancellationToken.None),
                    ProductOfferApproved e => new ProductOfferApprovedNotificationHandler(notifications, stores, offers, products).HandleAsync(e, CancellationToken.None),
                    ProductOfferRejected e => new ProductOfferRejectedNotificationHandler(notifications, stores, offers, products).HandleAsync(e, CancellationToken.None),
                    _ => null,
                };
                if (delivery is not null)
                {
                    await delivery;
                }
            }

            aggregate.ClearDomainEvents();
        }
    }
}
