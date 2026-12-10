using SouqSharm.Bookables.Domain.Bookings;
using SouqSharm.Bookables.Domain.Catalog;
using SouqSharm.Bookables.Domain.Categories;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Paging;

namespace SouqSharm.Bookables.Application.Abstractions;

/// <summary>The Bookables module's unit of work (schema bookables).</summary>
public interface IBookablesUnitOfWork : IUnitOfWork;

public interface IBookableRepository : IRepository<Bookable, BookableId>;

public interface IBookableCategoryRepository : IRepository<BookableCategory, BookableCategoryId>
{
    /// <summary>All categories of one kind (null = every kind).</summary>
    Task<IReadOnlyList<BookableCategory>> ListAsync(BookableKind? kind, CancellationToken cancellationToken = default);
}

public interface IBookingRequestRepository : IRepository<BookingRequest, BookingRequestId>
{
    /// <summary>The request created by one booking call (same customer, same Idempotency-Key).</summary>
    Task<BookingRequest?> FindByIdempotencyKeyAsync(Guid customerId, string key, CancellationToken cancellationToken = default);

    /// <summary>Still Requested and created before <paramref name="createdBefore"/>.</summary>
    Task<IReadOnlyList<BookingRequest>> ListStaleAsync(DateTimeOffset createdBefore, int max, CancellationToken cancellationToken = default);

    /// <summary>
    /// A customer's requests (<paramref name="customerId"/>) or a store's (<paramref name="storeId"/>): the ones that can be
    /// put on hold (Requested, Contacted, Confirmed), or the ones on hold when <paramref name="onHold"/> is true.
    /// </summary>
    Task<IReadOnlyList<BookingRequest>> ListForHoldAsync(Guid? customerId, Guid? storeId, bool onHold, CancellationToken cancellationToken = default);

    /// <summary>Requests not completed and not cancelled (on hold included) of a customer or a store.</summary>
    Task<int> CountOpenAsync(Guid? customerId, Guid? storeId, CancellationToken cancellationToken = default);
}

/// <summary>Next booking number from a database sequence (BK-100001…).</summary>
public interface IBookingNumberSequence
{
    Task<long> NextAsync(CancellationToken cancellationToken = default);
}

/// <summary>Team WhatsApp number, message per language and expiry ("Bookables" configuration section until S2).</summary>
public interface IBookablesSettings
{
    Task<BookablesSettings> GetAsync(CancellationToken cancellationToken = default);
}

/// <param name="WhatsAppNumber">International number (wa.me format); empty = no link.</param>
/// <param name="MessageTemplates">iso language → text with {name} and {bookings}.</param>
/// <param name="RequestedExpiry">Requested longer than this is cancelled by the system (default 48 h).</param>
public sealed record BookablesSettings(string WhatsAppNumber, IReadOnlyDictionary<string, string> MessageTemplates, TimeSpan RequestedExpiry);

/// <summary>Read-only lists (projections, no aggregates).</summary>
public interface IBookableQueries
{
    /// <summary>The team's review queue: waiting items, oldest first (one kind or all).</summary>
    Task<PagedList<BookableListItem>> ListPendingAsync(BookableKind? kind, PageRequest page, CancellationToken cancellationToken = default);

    /// <summary>
    /// The team's list of every activity, course and service: optional kind, state (approval state or "Archived"),
    /// store and search (lower case); newest first with the id as tie-breaker.
    /// </summary>
    Task<PagedList<BookableListItem>> ListAllAsync(BookableKind? kind, string? state, Guid? storeId, string? search, PageRequest page, CancellationToken cancellationToken = default);

    /// <summary>The merchant's items of one kind, optionally by state ("Pending", "Approved", "Rejected", "Archived").</summary>
    Task<PagedList<BookableListItem>> ListForStoreAsync(Guid storeId, BookableKind kind, string? state, PageRequest page, CancellationToken cancellationToken = default);

    /// <summary>Public catalog: approved, not archived items matching the filter.</summary>
    Task<PagedList<BookableCatalogRow>> BrowseAsync(BookableFilter filter, PageRequest page, CancellationToken cancellationToken = default);
}

public sealed record BookableListItem(
    Guid Id,
    Guid StoreId,
    string Kind,
    string Name,
    decimal Price,
    string Currency,
    string PriceUnit,
    string ApprovalState,
    bool IsArchived,
    DateTimeOffset SubmittedAtUtc,
    uint Version);

/// <param name="CategoryIds">The category and its sub-categories (empty = any).</param>
/// <param name="Search">Lower-case text matched against names in every language.</param>
/// <param name="StartsFrom">Courses: at least one intake on or after this day.</param>
/// <param name="Sort">"newest" (default), "price" or "-price".</param>
/// <param name="ExcludedStoreIds">Stores that cannot publish this kind right now: left out inside the query.</param>
public sealed record BookableFilter(
    BookableKind Kind,
    IReadOnlyCollection<BookableCategoryId> CategoryIds,
    Guid? StoreId,
    string? Search,
    decimal? MinPrice,
    decimal? MaxPrice,
    int? MaxDurationMinutes,
    DeliveryMode? DeliveryMode,
    string? AreaCode,
    DateOnly? StartsFrom,
    string? Sort,
    IReadOnlyCollection<Guid>? ExcludedStoreIds = null);

public sealed record BookableCatalogRow(
    Guid Id,
    Guid StoreId,
    Guid CategoryId,
    BookableContent Content,
    decimal Price,
    string Currency,
    PriceUnit PriceUnit,
    int? DurationMinutes,
    DeliveryMode DeliveryMode,
    string? AreaCode,
    string? ImageKey);

public interface IBookingQueries
{
    Task<PagedList<BookingListItem>> ListForCustomerAsync(Guid customerId, PageRequest page, CancellationToken cancellationToken = default);

    Task<PagedList<BookingListItem>> ListForStoreAsync(Guid storeId, string? status, PageRequest page, CancellationToken cancellationToken = default);

    /// <summary>Team list: by status, store, kind, number.</summary>
    Task<PagedList<BookingListItem>> ListAsync(BookingFilter filter, PageRequest page, CancellationToken cancellationToken = default);
}

public sealed record BookingFilter(string? Status, Guid? StoreId, string? Kind, string? Number);

public sealed record BookingListItem(
    Guid Id,
    string Number,
    Guid StoreId,
    string StoreNumber,
    Guid BookableId,
    string Kind,
    string BookableName,
    Guid CustomerId,
    string CustomerName,
    string Status,
    DateOnly? Date,
    int People,
    decimal Total,
    string Currency,
    DateTimeOffset CreatedAtUtc);
