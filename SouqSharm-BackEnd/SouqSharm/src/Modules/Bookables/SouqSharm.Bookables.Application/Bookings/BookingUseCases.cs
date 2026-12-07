using System.Globalization;
using SouqSharm.Bookables.Application.Abstractions;
using SouqSharm.Bookables.Application.Catalog;
using SouqSharm.Bookables.Application.Common;
using SouqSharm.Bookables.Domain.Bookings;
using SouqSharm.Bookables.Domain.Catalog;
using SouqSharm.Bookables.Domain.Details;
using SouqSharm.Bookables.Domain.Errors;
using SouqSharm.Identity.Contracts;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Messaging;
using SouqSharm.SharedKernel.Paging;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;
using SouqSharm.SharedServices.Contracts.Notifications;
using SouqSharm.Stores.Contracts;

namespace SouqSharm.Bookables.Application.Bookings;

internal sealed class RequestBookingHandler(
    IAccountDirectory accounts,
    IStoreDirectory stores,
    IBookableRepository bookables,
    IBookingRequestRepository bookings,
    IBookingNumberSequence numbers,
    IBookablesSettings settings,
    IBookablesUnitOfWork unitOfWork,
    INotificationService notifications,
    IPlatformTimeZone timeZone,
    IClock clock) : ICommandHandler<RequestBookingCommand, BookingPlaced>
{
    public async Task<Result<BookingPlaced>> HandleAsync(RequestBookingCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var key = command.IdempotencyKey?.Trim();
        if (string.IsNullOrEmpty(key) || key.Length > BookingRequest.MaxKeyLength)
        {
            return BookableErrors.KeyRequired(BookingRequest.MaxKeyLength);
        }

        var config = await settings.GetAsync(cancellationToken).ConfigureAwait(false);

        // Same key again (double tap, retry after a timeout): the same answer, nothing new.
        var earlier = await bookings.FindByIdempotencyKeyAsync(command.CustomerId, key, cancellationToken).ConfigureAwait(false);
        if (earlier is not null)
        {
            return Placed(earlier, config);
        }

        var customer = await accounts.FindAsync(command.CustomerId, cancellationToken).ConfigureAwait(false);
        if (customer is null || customer.Kind != AccountKind.Individual)
        {
            return BookableErrors.NotCustomer;
        }

        if (!customer.IsActive)
        {
            return BookableErrors.CustomerInactive;
        }

        var visible = await PublicBookables.VisibleAsync(bookables, stores, command.BookableId, cancellationToken).ConfigureAwait(false);
        if (visible is null)
        {
            return BookableErrors.NotBookable;
        }

        var (bookable, store) = visible.Value;
        var now = clock.UtcNow;
        var when = BookingRules.Check(bookable, command.Date, command.Time, command.People, now, timeZone);
        if (when.IsFailure)
        {
            return when.Error;
        }

        var options = BookingRules.Options(bookable, command.Options);
        if (options.IsFailure)
        {
            return options.Error;
        }

        var number = "BK-" + (await numbers.NextAsync(cancellationToken).ConfigureAwait(false)).ToString(CultureInfo.InvariantCulture);
        var placed = BookingRequest.Place(number, key, command.CustomerId, customer.DisplayName, customer.PreferredLanguage, bookable, store.StoreNumber,
            command.Date, when.Value, command.People, options.Value, command.Notes, now);
        if (placed.IsFailure)
        {
            return placed.Error;
        }

        // One transaction: the request and the notice to the store owner commit together.
        // Two calls with the same key at once: the unique (customer, key) index answers 409 to the second.
        var saved = await unitOfWork.ExecuteInTransactionAsync<Result>(
            async ct =>
            {
                bookings.Add(placed.Value);
                await unitOfWork.SaveChangesAsync(ct).ConfigureAwait(false);

                if (store.OwnerUserId is { } owner)
                {
                    await BookingNotices.SendAsync(
                        notifications,
                        new NotificationRequest(owner, "BKB.Booking.Requested", new Dictionary<string, string>
                        {
                            ["number"] = number,
                            ["name"] = bookable.Content.Name.Get(bookable.Content.SourceLanguage),
                        }),
                        ct).ConfigureAwait(false);
                }

                return Result.Success();
            },
            new TransactionOptions { RetryOnConflict = false, MaxRetries = 0 },
            cancellationToken).ConfigureAwait(false);

        if (saved.IsFailure)
        {
            return saved.Error;
        }

        return Placed(placed.Value, config);
    }

    private static BookingPlaced Placed(BookingRequest booking, BookablesSettings config) => new(
        booking.Id.Value,
        booking.Number,
        booking.Status.ToString(),
        booking.Total.Amount,
        booking.Total.Currency.Code,
        BookingWhatsAppLink.Build(config, booking.CustomerLanguage, booking.CustomerName, booking.Number));
}

/// <summary>
/// When and how many, per kind (the team confirms places on WhatsApp in v1: no automatic capacity). Dates and times
/// from the customer are local to the platform time zone (Platform:TimeZone); "today" and the lead time use it too.
/// </summary>
internal static class BookingRules
{
    private static readonly string[] Days = ["sun", "mon", "tue", "wed", "thu", "fri", "sat"];

    public static Result<TimeOnly?> Check(Bookable bookable, DateOnly? date, string? time, int people, DateTimeOffset now, IPlatformTimeZone timeZone)
    {
        var today = timeZone.Today(now);
        TimeOnly? at = null;
        if (!string.IsNullOrWhiteSpace(time))
        {
            if (!TimeOnly.TryParseExact(time.Trim(), "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
            {
                return BookableErrors.DateInvalid.ForField("time");
            }

            at = parsed;
        }

        if (date is not { } day || day < today)
        {
            return BookableErrors.DateInvalid.ForField("date");
        }

        var weekDay = Days[(int)day.DayOfWeek];
        switch (bookable.Details)
        {
            case ActivityDetails activity:
                if (people < activity.Capacity.MinPeople || people > activity.Capacity.MaxPeople)
                {
                    return BookableErrors.PeopleInvalid(activity.Capacity.MaxPeople).ForField("people");
                }

                if (activity.Schedule.Type == WeeklySchedule.Weekly && !activity.Schedule.Days.Contains(weekDay, StringComparer.Ordinal))
                {
                    return BookableErrors.DateInvalid.ForField("date");
                }

                if (activity.Schedule.StartTimes.Count > 0 && (at is null || !activity.Schedule.StartTimes.Contains(at.Value)))
                {
                    return BookableErrors.DateInvalid.ForField("time");
                }

                return Result.Success(at);

            case CourseDetails course:
                if (people is < 1 or > BookingRequest.MaxPeople)
                {
                    return BookableErrors.PeopleInvalid(BookingRequest.MaxPeople).ForField("people");
                }

                if (!course.Intakes.Any(i => i.StartsOn == day))
                {
                    return BookableErrors.IntakeUnknown.ForField("date");
                }

                return Result.Success<TimeOnly?>(null);

            case ServiceDetails service:
                if (people is < 1 or > BookingRequest.MaxPeople)
                {
                    return BookableErrors.PeopleInvalid(BookingRequest.MaxPeople).ForField("people");
                }

                if (!service.Availability.Days.Contains(weekDay, StringComparer.Ordinal)
                    || (at is { } visit && (visit < service.Availability.From || visit >= service.Availability.To)))
                {
                    return BookableErrors.DateInvalid.ForField(at is null ? "date" : "time");
                }

                var moment = timeZone.ToInstant(day, at ?? service.Availability.To);
                return moment < now.AddHours(service.LeadTimeHours)
                    ? Result.Failure<TimeOnly?>(BookableErrors.DateInvalid.ForField("date"))
                    : Result.Success(at);

            default:
                return BookableErrors.NotBookable;
        }
    }

    /// <summary>Service option codes, or "pickup" for an activity that offers it; prices copied in the item currency.</summary>
    public static Result<IReadOnlyList<BookedOption>> Options(Bookable bookable, IReadOnlyList<string>? codes)
    {
        var chosen = new List<BookedOption>();
        foreach (var code in (codes ?? []).Select(c => c?.Trim().ToLowerInvariant() ?? string.Empty).Distinct(StringComparer.Ordinal))
        {
            var option = Find(bookable, code);
            if (option is null)
            {
                return BookableErrors.OptionUnknown(code.Length > 30 ? code[..30] : code).ForField("options");
            }

            chosen.Add(option);
        }

        return Result.Success<IReadOnlyList<BookedOption>>(chosen);
    }

    private static BookedOption? Find(Bookable bookable, string code)
    {
        var currency = bookable.Price.Currency;
        return bookable.Details switch
        {
            ServiceDetails service => service.Options.FirstOrDefault(o => o.Code == code) is { } option
                ? new BookedOption(option.Code, option.Name, Money.Create(option.PriceAmount, currency).Value)
                : null,
            ActivityDetails { Pickup.Available: true } activity when code == "pickup" =>
                new BookedOption("pickup", LocalizedText.Create(LanguageCode.English, "Pickup").Value, Money.Create(activity.Pickup!.PriceAmount ?? 0, currency).Value),
            _ => null,
        };
    }
}

/// <summary>https://wa.me/{team number}?text={template in the customer's language with name and number}.</summary>
internal static class BookingWhatsAppLink
{
    public const string DefaultTemplate = "Hello, I am {name}. I would like to confirm booking request {bookings}.";

    public static string Build(BookablesSettings settings, string language, string customerName, string number)
    {
        var phone = new string(settings.WhatsAppNumber.Where(char.IsAsciiDigit).ToArray());
        if (phone.Length == 0)
        {
            return string.Empty;
        }

        var template = settings.MessageTemplates.TryGetValue(language, out var text) ? text
            : settings.MessageTemplates.TryGetValue("en", out var english) ? english
            : DefaultTemplate;
        var message = template
            .Replace("{name}", customerName, StringComparison.Ordinal)
            .Replace("{bookings}", number, StringComparison.Ordinal);
        return $"https://wa.me/{phone}?text={Uri.EscapeDataString(message)}";
    }
}

/// <summary>
/// Booking notices are sent inside the booking's transaction (the notification engine joins it): the request or the
/// new status and its notice commit together. A failure result (recipient not found) is skipped.
/// </summary>
internal static class BookingNotices
{
    public static async Task SendAsync(INotificationService notifications, NotificationRequest request, CancellationToken cancellationToken) =>
        _ = await notifications.NotifyAsync(request, cancellationToken).ConfigureAwait(false);
}

internal sealed class CancelMyBookingHandler(IBookingRequestRepository bookings, IBookablesUnitOfWork unitOfWork, IClock clock) : ICommandHandler<CancelMyBookingCommand>
{
    public async Task<Result> HandleAsync(CancelMyBookingCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var booking = await bookings.GetByIdAsync(new BookingRequestId(command.BookingId), cancellationToken).ConfigureAwait(false);
        if (booking is null || booking.CustomerId != command.CustomerId)
        {
            return BookableErrors.BookingNotFound;
        }

        var cancelled = booking.CancelByCustomer(command.Reason, clock.UtcNow);
        if (cancelled.IsFailure)
        {
            return cancelled;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }
}

internal sealed class ChangeBookingStatusHandler(IBookingRequestRepository bookings, IBookablesUnitOfWork unitOfWork, INotificationService notifications, IClock clock)
    : ICommandHandler<ChangeBookingStatusCommand>
{
    public async Task<Result> HandleAsync(ChangeBookingStatusCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        // One transaction: the new status and the notice to the customer commit together.
        return await unitOfWork.ExecuteInTransactionAsync<Result>(
            async ct =>
            {
                var booking = await bookings.GetByIdAsync(new BookingRequestId(command.BookingId), ct).ConfigureAwait(false);
                if (booking is null)
                {
                    return BookableErrors.BookingNotFound;
                }

                if (!Enum.TryParse<BookingStatus>(command.Status, ignoreCase: true, out var status) || !Enum.IsDefined(status) || status == BookingStatus.Requested)
                {
                    return BookableErrors.InvalidTransition(booking.Status.ToString(), command.Status ?? string.Empty).ForField("status");
                }

                var moved = booking.MoveTo(status, command.Note, command.ActorId, clock.UtcNow);
                if (moved.IsFailure)
                {
                    return moved;
                }

                await unitOfWork.SaveChangesAsync(ct).ConfigureAwait(false);
                await BookingNotices.SendAsync(
                    notifications,
                    new NotificationRequest(booking.CustomerId, "BKB.Booking.StatusChanged", new Dictionary<string, string>
                    {
                        ["number"] = booking.Number,
                        ["status"] = booking.Status.ToString(),
                    }),
                    ct).ConfigureAwait(false);
                return Result.Success();
            },
            new TransactionOptions { RetryOnConflict = false },
            cancellationToken).ConfigureAwait(false);
    }
}

internal sealed class ExpireStaleBookingsHandler(IBookingRequestRepository bookings, IBookablesSettings settings, IBookablesUnitOfWork unitOfWork, IClock clock)
    : ICommandHandler<ExpireStaleBookingsCommand, int>
{
    public const int BatchSize = 100;
    public const string Reason = "Expired: no answer in time.";

    public async Task<Result<int>> HandleAsync(ExpireStaleBookingsCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var config = await settings.GetAsync(cancellationToken).ConfigureAwait(false);
        var now = clock.UtcNow;
        var stale = await bookings.ListStaleAsync(now - config.RequestedExpiry, BatchSize, cancellationToken).ConfigureAwait(false);
        var expired = stale.Count(b => b.IsStale(now, config.RequestedExpiry) && b.Cancel(Reason, null, now).IsSuccess);
        if (expired > 0)
        {
            await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        return expired;
    }
}

internal sealed class ListMyBookingsHandler(IBookingQueries queries) : IQueryHandler<ListMyBookingsQuery, PagedList<BookingListItem>>
{
    public async Task<Result<PagedList<BookingListItem>>> HandleAsync(ListMyBookingsQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        return await queries.ListForCustomerAsync(query.CustomerId, new PageRequest(query.Page, query.PageSize), cancellationToken).ConfigureAwait(false);
    }
}

internal sealed class GetMyBookingHandler(IBookingRequestRepository bookings) : IQueryHandler<GetMyBookingQuery, BookingResponse>
{
    public async Task<Result<BookingResponse>> HandleAsync(GetMyBookingQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var booking = await bookings.GetByIdAsync(new BookingRequestId(query.BookingId), cancellationToken).ConfigureAwait(false);
        return booking is null || booking.CustomerId != query.CustomerId
            ? Result.Failure<BookingResponse>(BookableErrors.BookingNotFound)
            : BookingViews.Full(booking);
    }
}

internal sealed class ListStoreBookingsHandler(IStoreDirectory stores, IBookingQueries queries) : IQueryHandler<ListStoreBookingsQuery, PagedList<BookingListItem>>
{
    public async Task<Result<PagedList<BookingListItem>>> HandleAsync(ListStoreBookingsQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var store = await MerchantScope.StoreAsync(stores, query.MerchantId, cancellationToken).ConfigureAwait(false);
        if (store.IsFailure)
        {
            return Result.Failure<PagedList<BookingListItem>>(store.Error);
        }

        return await queries.ListForStoreAsync(store.Value.StoreId, query.Status, new PageRequest(query.Page, query.PageSize), cancellationToken).ConfigureAwait(false);
    }
}

internal sealed class GetStoreBookingHandler(IStoreDirectory stores, IBookingRequestRepository bookings) : IQueryHandler<GetStoreBookingQuery, BookingResponse>
{
    public async Task<Result<BookingResponse>> HandleAsync(GetStoreBookingQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var store = await MerchantScope.StoreAsync(stores, query.MerchantId, cancellationToken).ConfigureAwait(false);
        if (store.IsFailure)
        {
            return Result.Failure<BookingResponse>(store.Error);
        }

        var booking = await bookings.GetByIdAsync(new BookingRequestId(query.BookingId), cancellationToken).ConfigureAwait(false);
        return booking is null || booking.StoreId != store.Value.StoreId
            ? Result.Failure<BookingResponse>(BookableErrors.BookingNotFound)
            : BookingViews.Full(booking);
    }
}

internal sealed class ListBookingsHandler(IBookingQueries queries) : IQueryHandler<ListBookingsQuery, PagedList<BookingListItem>>
{
    public async Task<Result<PagedList<BookingListItem>>> HandleAsync(ListBookingsQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var filter = new BookingFilter(query.Status, query.StoreId, query.Kind, query.Number);
        return await queries.ListAsync(filter, new PageRequest(query.Page, query.PageSize), cancellationToken).ConfigureAwait(false);
    }
}

internal sealed class GetBookingHandler(IBookingRequestRepository bookings) : IQueryHandler<GetBookingQuery, BookingResponse>
{
    public async Task<Result<BookingResponse>> HandleAsync(GetBookingQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var booking = await bookings.GetByIdAsync(new BookingRequestId(query.BookingId), cancellationToken).ConfigureAwait(false);
        return booking is null ? Result.Failure<BookingResponse>(BookableErrors.BookingNotFound) : BookingViews.Full(booking);
    }
}

internal static class BookingViews
{
    public static BookingResponse Full(BookingRequest booking) => new(
        booking.Id.Value,
        booking.Number,
        booking.Status.ToString(),
        booking.BookableId.Value,
        BookableInput.Name(booking.Kind),
        BookableInput.ToIso(booking.BookableName)!,
        booking.StoreId,
        booking.StoreNumber,
        booking.CustomerId,
        booking.CustomerName,
        booking.Date,
        booking.Time?.ToString("HH:mm", CultureInfo.InvariantCulture),
        booking.People,
        booking.Options.Select(o => new BookedOptionResponse(o.Code, BookableInput.ToIso(o.Name)!, o.Price.Amount)).ToList(),
        booking.UnitPrice.Amount,
        booking.PriceUnit.ToString(),
        booking.Total.Amount,
        booking.Total.Currency.Code,
        booking.Notes,
        booking.CreatedAtUtc,
        booking.StatusLog.Select(s => new BookingStatusEntry(s.From?.ToString(), s.To.ToString(), s.Note, s.AtUtc)).ToList());
}
