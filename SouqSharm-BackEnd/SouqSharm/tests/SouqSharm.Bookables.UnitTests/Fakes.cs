using System.Text.Json.Nodes;
using SouqSharm.Bookables.Application.Abstractions;
using SouqSharm.Bookables.Domain.Bookings;
using SouqSharm.Bookables.Domain.Catalog;
using SouqSharm.Bookables.Domain.Categories;
using SouqSharm.Bookables.Domain.Details;
using SouqSharm.Identity.Contracts;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Paging;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;
using SouqSharm.SharedServices.Contracts.Notifications;
using SouqSharm.SharedServices.Contracts.Storage;
using SouqSharm.Stores.Contracts;

namespace SouqSharm.Bookables.UnitTests;

internal static class Data
{
    public static readonly Guid Merchant = Guid.Parse("0197b000-0000-7000-8000-000000000b01");
    public static readonly Guid Customer = Guid.Parse("0197b000-0000-7000-8000-000000000b02");
    public static readonly Guid Staff = Guid.Parse("0197b000-0000-7000-8000-000000000b03");
    public static readonly Guid StoreId = Guid.Parse("0197b000-0000-7000-8000-000000000b10");

    /// <summary>Monday 2026-12-07 10:00 UTC.</summary>
    public static readonly DateTimeOffset Now = new(2026, 12, 7, 10, 0, 0, TimeSpan.Zero);

    public static string Golden(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Golden", name + ".v1.json"));

    public static BookableDetails Details(BookableKind kind) =>
        DetailsJson.Read(kind, Golden(kind.ToString().ToLowerInvariant())).Value;

    /// <summary>Adds a Russian text next to every English one (what the team does at approval).</summary>
    public static string Translated(string json)
    {
        var node = JsonNode.Parse(json)!;
        Walk(node);
        return node.ToJsonString();

        static void Walk(JsonNode? node)
        {
            switch (node)
            {
                case JsonObject obj when obj.ContainsKey("en") && obj.All(p => p.Value is JsonValue):
                    obj["ru"] = obj["en"]!.GetValue<string>() + " (ru)";
                    break;
                case JsonObject obj:
                    foreach (var (_, child) in obj.ToList())
                    {
                        Walk(child);
                    }

                    break;
                case JsonArray array:
                    foreach (var child in array)
                    {
                        Walk(child);
                    }

                    break;
            }
        }
    }

    public static LocalizedText Text(string en, string? ar = null)
    {
        var map = new Dictionary<LanguageCode, string> { [LanguageCode.English] = en };
        if (ar is not null)
        {
            map[LanguageCode.Arabic] = ar;
        }

        return LocalizedText.Create(map).Value;
    }

    public static BookableContent Content(LanguageCode? source = null, string name = "Snorkeling trip") =>
        BookableContent.Create(source ?? LanguageCode.English, Text(name), Text("Ras Mohammed by boat"), [Text("Lunch included")]).Value;

    public static Money Egp(decimal amount) => Money.Create(amount, Currency.FromCode("EGP").Value).Value;

    public static Bookable Bookable(BookableKind kind, Guid? storeId = null, BookableCategoryId? category = null, bool approved = false)
    {
        var (unit, mode, duration) = kind switch
        {
            BookableKind.Activity => (PriceUnit.PerPerson, DeliveryMode.OnSite, (int?)240),
            BookableKind.Course => (PriceUnit.PerCourse, DeliveryMode.OnSite, (int?)720),
            _ => (PriceUnit.PerHour, DeliveryMode.AtCustomer, (int?)120),
        };

        var bookable = Domain.Catalog.Bookable.Create(storeId ?? StoreId, kind, category ?? BookableCategoryId.New(), Content(), Egp(500), unit, duration, mode,
            null, Details(kind), Merchant, Now).Value;
        if (approved)
        {
            Approve(bookable);
        }

        return bookable;
    }

    public static void Approve(Bookable bookable)
    {
        var content = BookableContent.Create(
            bookable.Content.SourceLanguage,
            All(bookable.Content.Name),
            bookable.Content.Description is null ? null : All(bookable.Content.Description),
            bookable.Content.Highlights.Select(All).ToList()).Value;
        var details = DetailsJson.Read(bookable.Kind, Translated(AddArabic(DetailsJson.Write(bookable.Details)))).Value;
        var approved = bookable.Approve(content, details, LanguageCode.Defaults, Staff, Now);
        if (approved.IsFailure)
        {
            throw new InvalidOperationException(approved.Error.Code);
        }
    }

    public static LocalizedText All(LocalizedText text) => LocalizedText.Create(new Dictionary<LanguageCode, string>
    {
        [LanguageCode.Arabic] = text.Get(LanguageCode.Arabic),
        [LanguageCode.English] = text.Get(LanguageCode.English),
        [LanguageCode.Russian] = text.Get(LanguageCode.Russian),
    }).Value;

    /// <summary>Adds an Arabic text next to every English one that has none (course bios are English only).</summary>
    private static string AddArabic(string json)
    {
        var node = JsonNode.Parse(json)!;
        Walk(node);
        return node.ToJsonString();

        static void Walk(JsonNode? node)
        {
            switch (node)
            {
                case JsonObject obj when obj.ContainsKey("en") && obj.All(p => p.Value is JsonValue):
                    obj["ar"] ??= obj["en"]!.GetValue<string>();
                    break;
                case JsonObject obj:
                    foreach (var (_, child) in obj.ToList())
                    {
                        Walk(child);
                    }

                    break;
                case JsonArray array:
                    foreach (var child in array)
                    {
                        Walk(child);
                    }

                    break;
            }
        }
    }

    public static StoreInfo Store(PublishCapabilities capabilities, bool active = true, Guid? storeId = null, Guid? owner = null) =>
        new(storeId ?? StoreId, "SS-100001", null, active ? StoreState.Active : StoreState.Suspended, false, "EGP", false, owner ?? Merchant, capabilities);
}

internal sealed class FakeClock : IClock
{
    public DateTimeOffset UtcNow { get; set; } = Data.Now;
}

internal sealed class FakeStores : IStoreDirectory
{
    public List<StoreInfo> Items { get; } = [];

    public Task<StoreInfo?> GetAsync(Guid storeId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Items.FirstOrDefault(s => s.StoreId == storeId));

    public Task<StoreInfo?> GetByOwnerAsync(Guid userId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Items.FirstOrDefault(s => s.OwnerUserId == userId));

    public Task<IReadOnlyList<StoreInfo>> GetManyAsync(IReadOnlyCollection<Guid> storeIds, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<StoreInfo>>(Items.Where(s => storeIds.Contains(s.StoreId)).ToList());
}

internal sealed class FakeBookables : IBookableRepository
{
    public List<Bookable> Items { get; } = [];

    public Task<Bookable?> GetByIdAsync(BookableId id, CancellationToken cancellationToken = default) => Task.FromResult(Items.FirstOrDefault(b => b.Id == id));

    public void Add(Bookable aggregate) => Items.Add(aggregate);

    public void Remove(Bookable aggregate) => Items.Remove(aggregate);
}

internal sealed class FakeCategories : IBookableCategoryRepository
{
    public List<BookableCategory> Items { get; } = [];

    public BookableCategory Add(BookableKind kind, string slug)
    {
        var category = BookableCategory.Create(kind, slug, Data.Text(slug), null, Data.Now).Value;
        Items.Add(category);
        return category;
    }

    public Task<BookableCategory?> GetByIdAsync(BookableCategoryId id, CancellationToken cancellationToken = default) => Task.FromResult(Items.FirstOrDefault(c => c.Id == id));

    public void Add(BookableCategory aggregate) => Items.Add(aggregate);

    public void Remove(BookableCategory aggregate) => Items.Remove(aggregate);

    public Task<IReadOnlyList<BookableCategory>> ListAsync(BookableKind? kind, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<BookableCategory>>(Items.Where(c => kind is null || c.Kind == kind).ToList());
}

internal sealed class FakeBookings : IBookingRequestRepository, IBookingNumberSequence
{
    private long _next = 100_000;

    public List<BookingRequest> Items { get; } = [];

    public Task<BookingRequest?> GetByIdAsync(BookingRequestId id, CancellationToken cancellationToken = default) => Task.FromResult(Items.FirstOrDefault(b => b.Id == id));

    public void Add(BookingRequest aggregate) => Items.Add(aggregate);

    public void Remove(BookingRequest aggregate) => Items.Remove(aggregate);

    public Task<BookingRequest?> FindByIdempotencyKeyAsync(Guid customerId, string key, CancellationToken cancellationToken = default) =>
        Task.FromResult(Items.FirstOrDefault(b => b.CustomerId == customerId && b.IdempotencyKey == key));

    public Task<IReadOnlyList<BookingRequest>> ListStaleAsync(DateTimeOffset createdBefore, int max, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<BookingRequest>>(Items.Where(b => b.Status == BookingStatus.Requested && b.CreatedAtUtc <= createdBefore).Take(max).ToList());

    public Task<IReadOnlyList<BookingRequest>> ListForHoldAsync(Guid? customerId, Guid? storeId, bool onHold, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<BookingRequest>>(Items
            .Where(b => (customerId is null || b.CustomerId == customerId) && (storeId is null || b.StoreId == storeId))
            .Where(b => onHold ? b.Status == BookingStatus.OnHold : b.CanBeHeld)
            .ToList());

    public Task<int> CountOpenAsync(Guid? customerId, Guid? storeId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Items.Count(b => (customerId is null || b.CustomerId == customerId) && (storeId is null || b.StoreId == storeId) && b.IsOpen));

    public Task<long> NextAsync(CancellationToken cancellationToken = default) => Task.FromResult(++_next);
}

internal sealed class FakeSettings : IBookablesSettings
{
    public BookablesSettings Value { get; set; } = new("+20 100 000 0000", new Dictionary<string, string>(), TimeSpan.FromHours(48));

    public Task<BookablesSettings> GetAsync(CancellationToken cancellationToken = default) => Task.FromResult(Value);
}

internal sealed class FakeAccounts : IAccountDirectory
{
    public Dictionary<Guid, AccountInfo> Items { get; } = new()
    {
        [Data.Customer] = new AccountInfo(Data.Customer, AccountKind.Individual, AccountState.Active, true, "Mona", "ar"),
        [Data.Merchant] = new AccountInfo(Data.Merchant, AccountKind.Merchant, AccountState.Active, true, "Hany", "ar"),
    };

    public Task<AccountInfo?> FindAsync(Guid userId, CancellationToken cancellationToken = default) => Task.FromResult(Items.GetValueOrDefault(userId));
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

internal sealed class FakeFiles : IStoredObjects
{
    public Dictionary<string, Guid> Uploads { get; } = [];

    public List<string> Claimed { get; } = [];

    public List<string> Released { get; } = [];

    public Task<Result> ClaimAsync(string key, Guid ownerId, string purpose, CancellationToken cancellationToken = default)
    {
        if (!Uploads.TryGetValue(key, out var owner) || owner != ownerId || purpose != StoragePurposes.BookableMedia)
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

internal sealed class FakeUnitOfWork : IBookablesUnitOfWork
{
    public int Saves { get; private set; }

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
        where TEntity : class => Task.CompletedTask;

    public Task AcquireAdvisoryLockAsync(string key, TimeSpan? timeout = null, CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task ReloadAsync<TEntity>(TEntity entity, CancellationToken cancellationToken = default)
        where TEntity : class => Task.CompletedTask;
}

/// <summary>The catalog lists are database projections: the use cases only pass the filter through.</summary>
internal sealed class FakeQueries : IBookableQueries
{
    public BookableFilter? LastFilter { get; private set; }

    public Task<PagedList<BookableListItem>> ListPendingAsync(BookableKind? kind, PageRequest page, CancellationToken cancellationToken = default) =>
        Task.FromResult(new PagedList<BookableListItem>([], page, 0));

    public Task<PagedList<BookableListItem>> ListForStoreAsync(Guid storeId, BookableKind kind, string? state, PageRequest page, CancellationToken cancellationToken = default) =>
        Task.FromResult(new PagedList<BookableListItem>([], page, 0));

    public Task<PagedList<BookableListItem>> ListAllAsync(BookableKind? kind, string? state, Guid? storeId, string? search, PageRequest page, CancellationToken cancellationToken = default) =>
        Task.FromResult(new PagedList<BookableListItem>([], page, 0));

    public Task<PagedList<BookableCatalogRow>> BrowseAsync(BookableFilter filter, PageRequest page, CancellationToken cancellationToken = default)
    {
        LastFilter = filter;
        return Task.FromResult(new PagedList<BookableCatalogRow>([], page, 0));
    }
}

internal sealed class FakeSellingIndex(params Guid[] blocked) : IStoreSellingIndex
{
    public PublishCapabilities? Asked { get; private set; }

    public Task<IReadOnlyCollection<Guid>> ListStoresThatCannotSellAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyCollection<Guid>>(blocked);

    public Task<IReadOnlyCollection<Guid>> ListStoresThatCannotPublishAsync(PublishCapabilities capability, CancellationToken cancellationToken = default)
    {
        Asked = capability;
        return Task.FromResult<IReadOnlyCollection<Guid>>(blocked);
    }
}

/// <summary>Delivers raised events to the notification consumers, like the outbox dispatcher after commit (ADR-0014).</summary>
internal static class NoticeDelivery
{
    public static async Task DeliverAsync(
        FakeNotifications notifications,
        FakeStores stores,
        FakeBookables bookables,
        FakeBookings bookings)
    {
        foreach (var booking in bookings.Items)
        {
            foreach (var domainEvent in booking.DomainEvents.ToList())
            {
                Task? delivery = domainEvent switch
                {
                    SouqSharm.Bookables.Domain.Bookings.BookingRequested e =>
                        new SouqSharm.Bookables.Application.Bookings.BookingRequestedNotificationHandler(notifications, stores, bookables, bookings).HandleAsync(e, CancellationToken.None),
                    SouqSharm.Bookables.Domain.Bookings.BookingStatusChanged e =>
                        new SouqSharm.Bookables.Application.Bookings.BookingStatusChangedNotificationHandler(notifications).HandleAsync(e, CancellationToken.None),
                    _ => null,
                };
                if (delivery is not null)
                {
                    await delivery;
                }
            }

            booking.ClearDomainEvents();
        }
    }
}
