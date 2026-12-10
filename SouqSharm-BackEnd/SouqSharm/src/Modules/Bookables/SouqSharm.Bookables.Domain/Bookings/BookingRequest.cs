using SouqSharm.Bookables.Domain.Catalog;
using SouqSharm.Bookables.Domain.Errors;
using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Bookables.Domain.Bookings;

public readonly record struct BookingRequestId(Guid Value) : IStronglyTypedId<Guid>
{
    public static BookingRequestId New() => new(Guid.CreateVersion7());

    public override string ToString() => Value.ToString();
}

/// <summary>Booking request statuses, in order. The team moves them; the customer may only cancel early.</summary>
public enum BookingStatus
{
    Requested = 1,
    Contacted = 2,
    Confirmed = 3,
    Completed = 4,
    Cancelled = 5,

    /// <summary>
    /// Paused while the customer's account (or the store and its owner) is suspended. Not a step of the flow: the request
    /// goes back to the status it had (kept in the status log) when the account is restored.
    /// </summary>
    OnHold = 6,
}

/// <summary>An option chosen at booking time, copied with its price (never changes afterwards).</summary>
public sealed record BookedOption(string Code, LocalizedText Name, Money Price);

/// <summary>One status change: from, to, note, who (null = the system), when.</summary>
public sealed record BookingStatusChange(BookingStatus? From, BookingStatus To, string? Note, Guid? ActorId, DateTimeOffset AtUtc);

/// <summary>
/// A customer's request to book an activity, a course or a service (no stock, no cart, no payment in v1). Created with
/// an Idempotency-Key, then followed by the team on WhatsApp like purchase requests. The name, prices and options are
/// copied at creation. Statuses only move forward; Cancelled needs a reason and is possible until Completed.
/// A request left in Requested past the expiry is cancelled by the system. Places are confirmed by the team (no
/// automatic capacity in v1).
/// </summary>
[Audited]
public sealed class BookingRequest : AggregateRoot<BookingRequestId>
{
    public const int MaxNotesLength = 1000;
    public const int MaxPeople = 500;
    public const int MaxOptions = 10;
    public const int MaxKeyLength = 100;

    private readonly List<BookedOption> _options = [];
    private readonly List<BookingStatusChange> _statusLog = [];

    private BookingRequest(BookingRequestId id, string number, string idempotencyKey, Guid customerId, string customerName, string customerLanguage, DateTimeOffset now)
        : base(id)
    {
        Number = number;
        IdempotencyKey = idempotencyKey;
        CustomerId = customerId;
        CustomerName = customerName;
        CustomerLanguage = customerLanguage;
        Status = BookingStatus.Requested;
        CreatedAtUtc = now;

        // Set by Place right after construction.
        StoreNumber = string.Empty;
        BookableName = null!;
        UnitPrice = null!;
        Total = null!;
    }

    /// <summary>Required by EF Core.</summary>
    private BookingRequest()
    {
        Number = string.Empty;
        IdempotencyKey = string.Empty;
        CustomerName = string.Empty;
        CustomerLanguage = string.Empty;
        StoreNumber = string.Empty;
        BookableName = null!;
        UnitPrice = null!;
        Total = null!;
    }

    /// <summary>"BK-100001".</summary>
    public string Number { get; private set; }

    public string IdempotencyKey { get; private set; }

    public Guid CustomerId { get; private set; }

    public string CustomerName { get; private set; }

    public string CustomerLanguage { get; private set; }

    public Guid StoreId { get; private set; }

    public string StoreNumber { get; private set; }

    public BookableId BookableId { get; private set; }

    public BookableKind Kind { get; private set; }

    public LocalizedText BookableName { get; private set; }

    /// <summary>The wished day (activities, services) or the chosen intake (courses).</summary>
    public DateOnly? Date { get; private set; }

    public TimeOnly? Time { get; private set; }

    public int People { get; private set; }

    public PriceUnit PriceUnit { get; private set; }

    public Money UnitPrice { get; private set; }

    /// <summary>Estimate shown to the customer: the team confirms the final amount on WhatsApp.</summary>
    public Money Total { get; private set; }

    public string? Notes { get; private set; }

    public BookingStatus Status { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public IReadOnlyList<BookedOption> Options => _options.AsReadOnly();

    public IReadOnlyList<BookingStatusChange> StatusLog => _statusLog.AsReadOnly();

    public bool IsOpen => Status is not (BookingStatus.Completed or BookingStatus.Cancelled);

    /// <param name="durationMinutes">For a per-hour price: the hours charged (rounded up, at least 1).</param>
    public static Result<BookingRequest> Place(
        string number,
        string idempotencyKey,
        Guid customerId,
        string customerName,
        string customerLanguage,
        Bookable bookable,
        string storeNumber,
        DateOnly? date,
        TimeOnly? time,
        int people,
        IReadOnlyList<BookedOption> options,
        string? notes,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(bookable);
        ArgumentNullException.ThrowIfNull(options);

        var key = idempotencyKey?.Trim();
        if (string.IsNullOrEmpty(key) || key.Length > MaxKeyLength)
        {
            return BookableErrors.KeyRequired(MaxKeyLength);
        }

        if (!bookable.IsVisible)
        {
            return BookableErrors.NotBookable;
        }

        if (people is < 1 or > MaxPeople)
        {
            return BookableErrors.PeopleInvalid(MaxPeople);
        }

        if (options.Count > MaxOptions || options.Select(o => o.Code).Distinct(StringComparer.Ordinal).Count() != options.Count)
        {
            return BookableErrors.OptionUnknown(options.Count > 0 ? options[^1].Code : "-");
        }

        if (options.Any(o => o.Price.Currency != bookable.Price.Currency))
        {
            return BookableErrors.CurrencyMismatch(bookable.Price.Currency);
        }

        var text = Clean(notes);
        if (text?.Length > MaxNotesLength || TextRules.HasUnsafeCharacters(text))
        {
            return BookableErrors.NotesTooLong(MaxNotesLength);
        }

        var request = new BookingRequest(new BookingRequestId(Guid.CreateVersion7(now)), number, key, customerId, customerName, customerLanguage, now)
        {
            StoreId = bookable.StoreId,
            StoreNumber = storeNumber,
            BookableId = bookable.Id,
            Kind = bookable.Kind,
            BookableName = bookable.Content.Name,
            Date = date,
            Time = time,
            People = people,
            PriceUnit = bookable.PriceUnit,
            UnitPrice = bookable.Price,
            Notes = text,
        };

        request._options.AddRange(options);
        request.Total = Estimate(bookable, people, options);
        request._statusLog.Add(new BookingStatusChange(null, BookingStatus.Requested, null, customerId, now));
        request.Raise(new BookingRequested(request.Id, number, bookable.StoreId, customerId, now));
        return request;
    }

    /// <summary>Team: Contacted, Confirmed, Completed (steps may be skipped, never backwards). Cancelled goes through <see cref="Cancel"/>.</summary>
    public Result MoveTo(BookingStatus status, string? note, Guid actorId, DateTimeOffset now)
    {
        if (status == BookingStatus.Cancelled)
        {
            return Cancel(note, actorId, now);
        }

        // On hold: nothing moves until the account is restored (cancelling is still allowed).
        if (!Enum.IsDefined(status) || !IsOpen || Status == BookingStatus.OnHold || status == BookingStatus.OnHold || status <= Status)
        {
            return BookableErrors.InvalidTransition(Status.ToString(), status.ToString());
        }

        var text = Clean(note);
        if (text?.Length > MaxNotesLength)
        {
            return BookableErrors.ReasonRequired(MaxNotesLength);
        }

        Log(status, text, actorId, now);
        return Result.Success();
    }

    /// <summary>Before Completed, with a reason. Null actor = the system (expiry).</summary>
    public Result Cancel(string? reason, Guid? actorId, DateTimeOffset now)
    {
        if (!IsOpen)
        {
            return BookableErrors.InvalidTransition(Status.ToString(), nameof(BookingStatus.Cancelled));
        }

        var text = Clean(reason);
        if (text is null || text.Length > MaxNotesLength)
        {
            return BookableErrors.ReasonRequired(MaxNotesLength);
        }

        Log(BookingStatus.Cancelled, text, actorId, now);
        return Result.Success();
    }

    /// <summary>The customer may cancel only before the team confirmed.</summary>
    public Result CancelByCustomer(string? reason, DateTimeOffset now) =>
        Status is BookingStatus.Requested or BookingStatus.Contacted
            ? Cancel(reason, CustomerId, now)
            : BookableErrors.InvalidTransition(Status.ToString(), nameof(BookingStatus.Cancelled));

    /// <summary>Requested, Contacted and Confirmed can be put on hold; Completed and Cancelled cannot.</summary>
    public bool CanBeHeld => Status is BookingStatus.Requested or BookingStatus.Contacted or BookingStatus.Confirmed;

    /// <summary>Pauses the request because an account was suspended; the status it had stays in the status log.</summary>
    public Result Hold(string? reason, Guid actorId, DateTimeOffset now)
    {
        if (!CanBeHeld)
        {
            return BookableErrors.InvalidTransition(Status.ToString(), nameof(BookingStatus.OnHold));
        }

        var text = Clean(reason);
        if (text is null || text.Length > MaxNotesLength)
        {
            return BookableErrors.ReasonRequired(MaxNotesLength);
        }

        Log(BookingStatus.OnHold, text, actorId, now);
        return Result.Success();
    }

    /// <summary>Back to the status before the hold (from the status log). Back in Requested, the 48 h count from now.</summary>
    public Result Release(string? note, Guid actorId, DateTimeOffset now)
    {
        if (Status != BookingStatus.OnHold)
        {
            return BookableErrors.InvalidTransition(Status.ToString(), "Released");
        }

        var held = _statusLog.Where(c => c.To == BookingStatus.OnHold).OrderBy(c => c.AtUtc).LastOrDefault();
        Log(held?.From ?? BookingStatus.Requested, Clean(note), actorId, now);
        return Result.Success();
    }

    /// <summary>When the request last entered Requested (placed, or released from a hold).</summary>
    public DateTimeOffset RequestedSinceUtc =>
        _statusLog.Where(c => c.To == BookingStatus.Requested).Select(c => (DateTimeOffset?)c.AtUtc).Max() ?? CreatedAtUtc;

    /// <summary>Still Requested <paramref name="ttl"/> after it entered Requested; a request on hold is never stale.</summary>
    public bool IsStale(DateTimeOffset now, TimeSpan ttl) => Status == BookingStatus.Requested && RequestedSinceUtc + ttl <= now;

    private static Money Estimate(Bookable bookable, int people, IReadOnlyList<BookedOption> options)
    {
        var factor = bookable.PriceUnit switch
        {
            PriceUnit.PerPerson or PriceUnit.PerCourse => people,
            PriceUnit.PerHour => bookable.DurationMinutes is { } minutes ? Math.Max(1, (minutes + 59) / 60) : 1,
            _ => 1,
        };

        var total = bookable.Price.Multiply(factor).Value;
        foreach (var option in options)
        {
            total = total.Add(option.Price).Value;
        }

        return total;
    }

    private static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    private void Log(BookingStatus to, string? note, Guid? actorId, DateTimeOffset now)
    {
        _statusLog.Add(new BookingStatusChange(Status, to, note, actorId, now));
        var from = Status;
        Status = to;
        Raise(new BookingStatusChanged(Id, Number, CustomerId, from, to, now, actorId));
    }
}

public sealed record BookingRequested(BookingRequestId BookingId, string Number, Guid StoreId, Guid CustomerId, DateTimeOffset At) : DomainEvent(At);

/// <param name="ActorId">
/// Who moved it: a team member (the customer is notified), the customer themselves cancelling, or null for
/// the system (expiry) — the last two send no notice, as before. Defaults null so stored payloads from
/// before this field existed deserialize as a system move.
/// </param>
public sealed record BookingStatusChanged(BookingRequestId BookingId, string Number, Guid CustomerId, BookingStatus From, BookingStatus To, DateTimeOffset At, Guid? ActorId = null) : DomainEvent(At);
