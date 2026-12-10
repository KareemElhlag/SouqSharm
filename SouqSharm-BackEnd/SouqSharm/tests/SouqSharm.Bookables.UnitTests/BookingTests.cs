using SouqSharm.Bookables.Application.Bookings;
using SouqSharm.Bookables.Domain.Bookings;
using SouqSharm.Bookables.Domain.Catalog;
using SouqSharm.Bookables.Domain.Errors;
using SouqSharm.Bookables.Domain.Notifications;
using SouqSharm.Identity.Contracts;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;
using SouqSharm.Stores.Contracts;

namespace SouqSharm.Bookables.UnitTests;

/// <summary>Booking requests (plan section 6): no stock, no cart, WhatsApp to the team, forward-only statuses.</summary>
public sealed class BookingTests
{
    // Data.Now is Monday 2026-12-07; the activity runs Sat, Mon, Wed at 09:00 and 14:00.
    private static readonly DateOnly Wednesday = new(2026, 12, 9);

    private readonly FakeStores _stores = new();
    private readonly FakeBookables _bookables = new();
    private readonly FakeBookings _bookings = new();
    private readonly FakeSettings _settings = new();
    private readonly FakeAccounts _accounts = new();
    private readonly FakeNotifications _notifications = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FakeClock _clock = new();

    [Fact]
    public async Task Activity_Booking_CopiesThePrice_LinksWhatsApp_AndTellsTheMerchant()
    {
        var activity = Listed(BookableKind.Activity);

        var result = await Book(activity, Wednesday, "09:00", people: 3, options: ["pickup"]);
        await NoticeDelivery.DeliverAsync(_notifications, _stores, _bookables, _bookings);

        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Code + " " + result.Error.Field : null);
        Assert.Equal("BK-100001", result.Value.Number);
        Assert.Equal(3 * 500 + 100, result.Value.Total);
        Assert.StartsWith("https://wa.me/201000000000?text=", result.Value.WhatsAppUrl, StringComparison.Ordinal);
        Assert.Contains("BK-100001", Uri.UnescapeDataString(result.Value.WhatsAppUrl), StringComparison.Ordinal);
        var notice = Assert.Single(_notifications.Sent);
        Assert.Equal((Data.Merchant, "BKB.Booking.Requested"), (notice.RecipientUserId, notice.TemplateKey));
    }

    [Fact]
    public async Task SameKeyAgain_ReturnsTheSameRequest()
    {
        var activity = Listed(BookableKind.Activity);

        var first = await Book(activity, Wednesday, "09:00", key: "k-1");
        var again = await Book(activity, Wednesday, "14:00", key: "k-1");

        Assert.Equal(first.Value.Id, again.Value.Id);
        Assert.Single(_bookings.Items);
        Assert.Equal(BookablesErrorCodes.Booking.KeyRequired, (await Book(activity, Wednesday, "09:00", key: " ")).Error.Code);
    }

    [Theory]
    [InlineData("2026-12-08", "09:00", 2, "date")]
    [InlineData("2026-12-09", "10:00", 2, "time")]
    [InlineData("2026-12-09", null, 2, "time")]
    [InlineData("2026-12-05", "09:00", 2, "date")]
    [InlineData("2026-12-09", "09:00", 1, "people")]
    [InlineData("2026-12-09", "09:00", 13, "people")]
    public async Task Activity_FollowsItsScheduleAndGroupSize(string date, string? time, int people, string field)
    {
        var activity = Listed(BookableKind.Activity);

        var result = await Book(activity, DateOnly.Parse(date, System.Globalization.CultureInfo.InvariantCulture), time, people);

        Assert.Equal(field, result.Error.Field);
    }

    [Fact]
    public async Task Course_IsBookedOnAStartDate_PerStudent()
    {
        var course = Listed(BookableKind.Course);

        var wrongDay = await Book(course, new DateOnly(2027, 1, 11), null, 2);
        var intake = await Book(course, new DateOnly(2027, 1, 10), null, 2, key: "k-2");

        Assert.Equal(BookablesErrorCodes.Booking.IntakeUnknown, wrongDay.Error.Code);
        Assert.Equal(1000m, intake.Value.Total);
        Assert.Null(_bookings.Items.Single().Time);
    }

    [Fact]
    public async Task Service_RespectsDaysHoursLeadTime_AndPricesOptions()
    {
        var service = Listed(BookableKind.Service);

        var tooSoon = await Book(service, new DateOnly(2026, 12, 7), "18:00", 1);
        var friday = await Book(service, new DateOnly(2026, 12, 11), "12:00", 1);
        var late = await Book(service, new DateOnly(2026, 12, 9), "23:00", 1);
        var unknown = await Book(service, new DateOnly(2026, 12, 9), "12:00", 1, options: ["gold"]);
        var booked = await Book(service, new DateOnly(2026, 12, 9), "12:00", 1, options: ["deep", "windows"], key: "k-3");

        Assert.Equal(BookablesErrorCodes.Booking.DateInvalid, tooSoon.Error.Code);
        Assert.Equal(BookablesErrorCodes.Booking.DateInvalid, friday.Error.Code);
        Assert.Equal(BookablesErrorCodes.Booking.DateInvalid, late.Error.Code);
        Assert.Equal(BookablesErrorCodes.Booking.OptionUnknown, unknown.Error.Code);
        Assert.Equal(500m * 2 + 250 + 80, booked.Value.Total);
    }

    [Fact]
    public async Task OnlyVisibleItems_OfStoresThatCanPublish_AreBooked_ByCustomers()
    {
        var hidden = Data.Bookable(BookableKind.Activity);
        _bookables.Add(hidden);
        var activity = Listed(BookableKind.Activity);

        Assert.Equal(BookablesErrorCodes.Booking.NotBookable, (await Book(hidden, Wednesday, "09:00")).Error.Code);
        Assert.Equal(BookablesErrorCodes.Booking.NotCustomer, (await Book(activity, Wednesday, "09:00", customer: Data.Merchant)).Error.Code);
        _stores.Items[0] = Data.Store(PublishCapabilities.Courses | PublishCapabilities.Services);
        Assert.Equal(BookablesErrorCodes.Booking.NotBookable, (await Book(activity, Wednesday, "09:00")).Error.Code);
    }

    [Fact]
    public async Task Team_MovesForwardOnly_TheCustomerIsTold_AndCancelsOnlyEarly()
    {
        var activity = Listed(BookableKind.Activity);
        var placed = await Book(activity, Wednesday, "09:00");
        var change = new ChangeBookingStatusHandler(_bookings, _unitOfWork, _clock);
        var cancel = new CancelMyBookingHandler(_bookings, _unitOfWork, _clock);

        Assert.True((await change.HandleAsync(new ChangeBookingStatusCommand(placed.Value.Id, "Confirmed", null, Data.Staff), CancellationToken.None)).IsSuccess);
        var back = await change.HandleAsync(new ChangeBookingStatusCommand(placed.Value.Id, "Contacted", null, Data.Staff), CancellationToken.None);
        var late = await cancel.HandleAsync(new CancelMyBookingCommand(Data.Customer, placed.Value.Id, "changed my mind"), CancellationToken.None);
        var noReason = await change.HandleAsync(new ChangeBookingStatusCommand(placed.Value.Id, "Cancelled", " ", Data.Staff), CancellationToken.None);

        Assert.Equal(BookablesErrorCodes.Booking.InvalidTransition, back.Error.Code);
        Assert.Equal(BookablesErrorCodes.Booking.InvalidTransition, late.Error.Code);
        Assert.Equal(BookablesErrorCodes.Booking.ReasonRequired, noReason.Error.Code);
        await NoticeDelivery.DeliverAsync(_notifications, _stores, _bookables, _bookings);
        Assert.Contains(_notifications.Sent, n => n.TemplateKey == "BKB.Booking.StatusChanged" && n.RecipientUserId == Data.Customer && n.Parameters["status"] == "Confirmed");
        Assert.Equal(BookingStatus.Confirmed, _bookings.Items.Single().Status);
    }

    [Fact]
    public async Task Customer_CancelsOwnRequestOnly()
    {
        var activity = Listed(BookableKind.Activity);
        var placed = await Book(activity, Wednesday, "09:00");
        var cancel = new CancelMyBookingHandler(_bookings, _unitOfWork, _clock);

        var other = await cancel.HandleAsync(new CancelMyBookingCommand(Guid.NewGuid(), placed.Value.Id, "x"), CancellationToken.None);
        var mine = await cancel.HandleAsync(new CancelMyBookingCommand(Data.Customer, placed.Value.Id, "plans changed"), CancellationToken.None);

        Assert.Equal(BookablesErrorCodes.Booking.NotFound, other.Error.Code);
        Assert.True(mine.IsSuccess);
        Assert.Equal(BookingStatus.Cancelled, _bookings.Items.Single().Status);
    }

    [Fact]
    public async Task Requested_PastTheExpiry_IsCancelledBySystem()
    {
        var activity = Listed(BookableKind.Activity);
        await Book(activity, Wednesday, "09:00");
        var expire = new ExpireStaleBookingsHandler(_bookings, _settings, _unitOfWork, _clock);

        _clock.UtcNow = Data.Now.AddHours(47);
        Assert.Equal(0, (await expire.HandleAsync(new ExpireStaleBookingsCommand(), CancellationToken.None)).Value);
        _clock.UtcNow = Data.Now.AddHours(48);
        Assert.Equal(1, (await expire.HandleAsync(new ExpireStaleBookingsCommand(), CancellationToken.None)).Value);

        var booking = _bookings.Items.Single();
        Assert.Equal(BookingStatus.Cancelled, booking.Status);
        Assert.Null(booking.StatusLog[^1].ActorId);
    }

    [Fact]
    public async Task Today_IsTheCairoDay_NotTheUtcDay()
    {
        var activity = Listed(BookableKind.Activity);
        _clock.UtcNow = new DateTimeOffset(2026, 12, 7, 23, 30, 0, TimeSpan.Zero); // Tuesday 01:30 in Cairo

        var monday = await Book(activity, new DateOnly(2026, 12, 7), "09:00");

        Assert.Equal((BookablesErrorCodes.Booking.DateInvalid, "date"), (monday.Error.Code, monday.Error.Field));
    }

    [Fact]
    public async Task LeadTime_ReadsTheVisitInCairoTime()
    {
        var service = Listed(BookableKind.Service); // now: Monday 12:00 Cairo, 24 h lead time

        var tooSoon = await Book(service, new DateOnly(2026, 12, 8), "11:00", 1);
        var inTime = await Book(service, new DateOnly(2026, 12, 8), "12:30", 1, key: "k-4");

        Assert.Equal(BookablesErrorCodes.Booking.DateInvalid, tooSoon.Error.Code);
        Assert.True(inTime.IsSuccess, inTime.IsFailure ? inTime.Error.Code : null);
        Assert.Equal(new DateOnly(2026, 12, 8), _bookings.Items.Single().Date);
    }

    private Bookable Listed(BookableKind kind)
    {
        if (_stores.Items.Count == 0)
        {
            _stores.Items.Add(Data.Store(PublishCapabilities.Activities | PublishCapabilities.Courses | PublishCapabilities.Services));
        }

        var bookable = Data.Bookable(kind, approved: true);
        _bookables.Add(bookable);
        return bookable;
    }

    private Task<Result<BookingPlaced>> Book(
        Bookable bookable,
        DateOnly date,
        string? time,
        int people = 2,
        IReadOnlyList<string>? options = null,
        string key = "key",
        Guid? customer = null)
    {
        var handler = new RequestBookingHandler(_accounts, _stores, _bookables, _bookings, _bookings, _settings, _unitOfWork, PlatformTimeZone.Default, _clock);
        return handler.HandleAsync(new RequestBookingCommand(customer ?? Data.Customer, key, bookable.Id.Value, date, time, people, options, null), CancellationToken.None);
    }

    [Fact]
    public async Task Hold_PausesTheBooking_ExpiryIgnoresIt_AndReleaseRestartsThe48Hours()
    {
        var activity = Listed(BookableKind.Activity);
        await Book(activity, Wednesday, "09:00");
        var booking = Assert.Single(_bookings.Items);
        var holds = new BookingHolds(_bookings, _unitOfWork, _clock, []);

        var held = await holds.HoldAsync(HoldTarget.Customer(Data.Customer), "Fraud reports", Data.Staff, CancellationToken.None);
        Assert.Equal((1, BookingStatus.OnHold), (held, booking.Status));
        Assert.Equal(("Fraud reports", Data.Staff), (booking.StatusLog[^1].Note, booking.StatusLog[^1].ActorId));
        Assert.False(booking.IsStale(Data.Now.AddDays(10), TimeSpan.FromHours(48)));
        Assert.Equal(1, await holds.CountOpenAsync(HoldTarget.Customer(Data.Customer), CancellationToken.None));

        // On hold: the team cannot move it, but can still cancel it.
        Assert.True(booking.MoveTo(BookingStatus.Confirmed, null, Data.Staff, Data.Now).IsFailure);

        _clock.UtcNow = Data.Now.AddDays(3);
        var released = await holds.ReleaseAsync(HoldTarget.Customer(Data.Customer), Data.Staff, CancellationToken.None);

        Assert.Equal((1, BookingStatus.Requested), (released, booking.Status));
        await NoticeDelivery.DeliverAsync(_notifications, _stores, _bookables, _bookings);
        Assert.False(booking.IsStale(Data.Now.AddDays(4), TimeSpan.FromHours(48)));
        Assert.True(booking.IsStale(Data.Now.AddDays(5), TimeSpan.FromHours(48)));
        Assert.Contains(_notifications.Sent, n => n.TemplateKey == BookablesNotifications.BookingHeld);
        Assert.Contains(_notifications.Sent, n => n.TemplateKey == BookablesNotifications.BookingResumed && n.Parameters["status"] == "Requested");
    }

    [Fact]
    public async Task Hold_ForAStore_LeavesOtherStoresAlone()
    {
        var activity = Listed(BookableKind.Activity);
        await Book(activity, Wednesday, "09:00");
        var holds = new BookingHolds(_bookings, _unitOfWork, _clock, []);

        Assert.Equal(0, await holds.HoldAsync(HoldTarget.Store(Guid.NewGuid()), "Fraud", Data.Staff, CancellationToken.None));
        Assert.Equal(BookingStatus.Requested, Assert.Single(_bookings.Items).Status);
    }

    [Fact]
    public async Task HeldForTwoReasons_StaysOnHold_UntilBothTheBuyerAndTheStoreAreBack()
    {
        var activity = Listed(BookableKind.Activity);
        await Book(activity, Wednesday, "09:00");
        var booking = Assert.Single(_bookings.Items);
        var stores = new FakeHoldBlocker(HoldSubject.Store);
        var customers = new FakeHoldBlocker(HoldSubject.Customer);
        var holds = new BookingHolds(_bookings, _unitOfWork, _clock, [stores, customers]);

        customers.Suspended.Add(Data.Customer);
        Assert.Equal(1, await holds.HoldAsync(HoldTarget.Customer(Data.Customer), "buyer", Data.Staff, CancellationToken.None));
        stores.Suspended.Add(booking.StoreId);
        Assert.Equal(0, await holds.HoldAsync(HoldTarget.Store(booking.StoreId), "store", Data.Staff, CancellationToken.None));

        // The store is restored first: the buyer is still suspended, so the booking stays on hold.
        stores.Suspended.Remove(booking.StoreId);
        Assert.Equal(0, await holds.ReleaseAsync(HoldTarget.Store(booking.StoreId), Data.Staff, CancellationToken.None));
        Assert.Equal(BookingStatus.OnHold, booking.Status);

        customers.Suspended.Remove(Data.Customer);
        Assert.Equal(1, await holds.ReleaseAsync(HoldTarget.Customer(Data.Customer), Data.Staff, CancellationToken.None));
        Assert.Equal(BookingStatus.Requested, booking.Status);
    }

    [Fact]
    public async Task ReleaseForACustomer_KeepsTheBookingsOfASuspendedStoreOnHold()
    {
        var activity = Listed(BookableKind.Activity);
        await Book(activity, Wednesday, "09:00");
        var booking = Assert.Single(_bookings.Items);
        var stores = new FakeHoldBlocker(HoldSubject.Store);
        var holds = new BookingHolds(_bookings, _unitOfWork, _clock, [stores]);

        await holds.HoldAsync(HoldTarget.Customer(Data.Customer), "buyer", Data.Staff, CancellationToken.None);
        stores.Suspended.Add(booking.StoreId);

        Assert.Equal(0, await holds.ReleaseAsync(HoldTarget.Customer(Data.Customer), Data.Staff, CancellationToken.None));
        await NoticeDelivery.DeliverAsync(_notifications, _stores, _bookables, _bookings);
        Assert.Equal(BookingStatus.OnHold, booking.Status);
        Assert.DoesNotContain(_notifications.Sent, n => n.TemplateKey == BookablesNotifications.BookingResumed);
    }
}
