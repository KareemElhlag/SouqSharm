using SouqSharm.Bookables.Application.Abstractions;
using SouqSharm.SharedKernel.Messaging;
using SouqSharm.SharedKernel.Paging;

namespace SouqSharm.Bookables.Application.Bookings;

/// <summary>
/// POST /api/bookings with an Idempotency-Key header: a booking request for one activity, course or service.
/// <paramref name="Date"/>: the day (activities, services) or one of the course start dates; <paramref name="Time"/>
/// "HH:mm" (activities: one of the start times; services: inside the opening hours). <paramref name="Options"/>: service
/// option codes, or "pickup" for an activity with pickup. The same key again returns the same request.
/// </summary>
public sealed record RequestBookingCommand(
    Guid CustomerId,
    string? IdempotencyKey,
    Guid BookableId,
    DateOnly? Date,
    string? Time,
    int People,
    IReadOnlyList<string>? Options,
    string? Notes) : ICommand<BookingPlaced>;

/// <param name="WhatsAppUrl">Link to the team's WhatsApp with the booking number (empty when no number is configured).</param>
public sealed record BookingPlaced(Guid Id, string Number, string Status, decimal Total, string Currency, string WhatsAppUrl);

public sealed record CancelMyBookingCommand(Guid CustomerId, Guid BookingId, string Reason) : ICommand;

public sealed record ListMyBookingsQuery(Guid CustomerId, int Page = 1, int PageSize = 20) : IQuery<PagedList<BookingListItem>>;

public sealed record GetMyBookingQuery(Guid CustomerId, Guid BookingId) : IQuery<BookingResponse>;

/// <summary>GET api/merchant/bookings: the merchant reads its store's requests (no changes: the team follows them).</summary>
public sealed record ListStoreBookingsQuery(Guid MerchantId, string? Status, int Page = 1, int PageSize = 20) : IQuery<PagedList<BookingListItem>>;

public sealed record GetStoreBookingQuery(Guid MerchantId, Guid BookingId) : IQuery<BookingResponse>;

/// <summary>Team list (permission orders.manage).</summary>
public sealed record ListBookingsQuery(string? Status, Guid? StoreId, string? Kind, string? Number, int Page = 1, int PageSize = 20) : IQuery<PagedList<BookingListItem>>;

public sealed record GetBookingQuery(Guid BookingId) : IQuery<BookingResponse>;

/// <summary>Team: Contacted, Confirmed, Completed or Cancelled (with a reason in <paramref name="Note"/>).</summary>
public sealed record ChangeBookingStatusCommand(Guid BookingId, string Status, string? Note, Guid ActorId) : ICommand;

/// <summary>Cancels requests left in Requested past the expiry (job every 15 minutes). Returns how many.</summary>
public sealed record ExpireStaleBookingsCommand : ICommand<int>;

public sealed record BookingResponse(
    Guid Id,
    string Number,
    string Status,
    Guid BookableId,
    string Kind,
    IReadOnlyDictionary<string, string> BookableName,
    Guid StoreId,
    string StoreNumber,
    Guid CustomerId,
    string CustomerName,
    DateOnly? Date,
    string? Time,
    int People,
    IReadOnlyList<BookedOptionResponse> Options,
    decimal UnitPrice,
    string PriceUnit,
    decimal Total,
    string Currency,
    string? Notes,
    DateTimeOffset CreatedAtUtc,
    IReadOnlyList<BookingStatusEntry> History);

public sealed record BookedOptionResponse(string Code, IReadOnlyDictionary<string, string> Name, decimal Price);

public sealed record BookingStatusEntry(string? From, string To, string? Note, DateTimeOffset AtUtc);
