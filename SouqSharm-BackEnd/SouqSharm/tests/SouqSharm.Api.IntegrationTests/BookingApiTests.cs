using System.Globalization;
using System.Net;
using System.Text.Json;

namespace SouqSharm.Api.IntegrationTests;

/// <summary>
/// Booking requests over HTTP on a real database: what a request stores, the Idempotency-Key contract, and who may
/// read a booking request. No payment and no status changes here.
/// </summary>
public sealed class BookingApiTests(MvpApiFactory factory) : IClassFixture<MvpApiFactory>
{
    private const int Activities = 4;

    private readonly MvpApi _api = new(factory);

    [Fact]
    public async Task BookingRequest_IsStored_AndTheCustomerAndStoreReadItBack()
    {
        var (admin, seller, activityId) = await BookableActivityAsync();
        var customer = await _api.CustomerAsync();
        var date = _api.Today.AddDays(7);

        var placed = await BookAsync(customer, activityId, date, people: 2, MvpApi.Unique("booking"));
        var bookingId = placed.GetProperty("id").GetGuid();
        Assert.Equal("Requested", placed.GetProperty("status").GetString());
        Assert.Equal("EGP", placed.GetProperty("currency").GetString());

        var details = await _api.ExpectAsync(HttpStatusCode.OK, HttpMethod.Get, $"/api/bookings/{bookingId}", customer.Token);
        Assert.Equal(placed.GetProperty("number").GetString(), details.GetProperty("number").GetString());
        Assert.Equal("Requested", details.GetProperty("status").GetString());
        Assert.Equal(activityId, details.GetProperty("bookableId").GetGuid());
        Assert.Equal(seller.StoreId, details.GetProperty("storeId").GetGuid());
        Assert.Equal(customer.UserId, details.GetProperty("customerId").GetGuid());
        Assert.Equal(date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), details.GetProperty("date").GetString());
        Assert.Equal("09:00", details.GetProperty("time").GetString());

        var mine = await _api.ExpectAsync(HttpStatusCode.OK, HttpMethod.Get, "/api/bookings", customer.Token);
        Assert.Equal(new[] { bookingId }, MvpApi.Ids(mine));

        var storeView = await _api.ExpectAsync(HttpStatusCode.OK, HttpMethod.Get, $"/api/merchant/bookings/{bookingId}", seller.Owner.Token);
        Assert.Equal("Requested", storeView.GetProperty("status").GetString());

        var team = await _api.ExpectAsync(HttpStatusCode.OK, HttpMethod.Get, $"/api/admin/bookings/{bookingId}", admin);
        Assert.Equal(seller.StoreId, team.GetProperty("storeId").GetGuid());
    }

    [Fact]
    public async Task BookingRequest_WithTheSameKey_ReturnsTheSameRequest()
    {
        var (_, _, activityId) = await BookableActivityAsync();
        var customer = await _api.CustomerAsync();
        var date = _api.Today.AddDays(7);
        var key = MvpApi.Unique("booking");

        var first = await BookAsync(customer, activityId, date, people: 2, key);
        var second = await BookAsync(customer, activityId, date, people: 2, key);

        Assert.Equal(first.GetProperty("id").GetGuid(), second.GetProperty("id").GetGuid());
        var mine = await _api.ExpectAsync(HttpStatusCode.OK, HttpMethod.Get, "/api/bookings", customer.Token);
        Assert.Equal(new[] { first.GetProperty("id").GetGuid() }, MvpApi.Ids(mine));
    }

    [Fact]
    public async Task BookingRequest_NeedsAVerifiedAccount_AndAnApprovedActivity()
    {
        var (admin, seller, activityId) = await BookableActivityAsync();
        var date = _api.Today.AddDays(7);

        var unverified = await _api.CustomerAsync(verified: false);
        Assert.Equal(HttpStatusCode.Forbidden, await _api.StatusAsync(HttpMethod.Post, "/api/bookings", unverified.Token, Booking(activityId, date, 2), MvpApi.Unique("booking")));

        var customer = await _api.CustomerAsync();
        var category = await _api.ActivityCategoryAsync(admin);
        var pendingId = await _api.PendingActivityAsync(seller, category, MvpApi.Unique("Night safari"));
        using (var pending = await _api.SendAsync(HttpMethod.Post, "/api/bookings", customer.Token, Booking(pendingId, date, 2), MvpApi.Unique("booking")))
        {
            Assert.False(pending.IsSuccessStatusCode, $"Booking a pending activity answered {(int)pending.StatusCode}.");
        }

        var mine = await _api.ExpectAsync(HttpStatusCode.OK, HttpMethod.Get, "/api/bookings", customer.Token);
        Assert.Empty(MvpApi.Ids(mine));
    }

    [Fact]
    public async Task ABookingRequest_IsReadOnlyByItsCustomer_ItsStore_AndTheTeam()
    {
        var (admin, seller, activityId) = await BookableActivityAsync();
        var customer = await _api.CustomerAsync();
        var bookingId = (await BookAsync(customer, activityId, _api.Today.AddDays(7), people: 1, MvpApi.Unique("booking"))).GetProperty("id").GetGuid();

        var otherCustomer = await _api.CustomerAsync();
        Assert.Equal(HttpStatusCode.NotFound, await _api.StatusAsync(HttpMethod.Get, $"/api/bookings/{bookingId}", otherCustomer.Token));
        var theirs = await _api.ExpectAsync(HttpStatusCode.OK, HttpMethod.Get, "/api/bookings", otherCustomer.Token);
        Assert.DoesNotContain(bookingId, MvpApi.Ids(theirs));

        var otherSeller = await _api.ActiveStoreAsync(admin, Activities);
        Assert.Equal(HttpStatusCode.NotFound, await _api.StatusAsync(HttpMethod.Get, $"/api/merchant/bookings/{bookingId}", otherSeller.Owner.Token));
        var otherStoreBookings = await _api.ExpectAsync(HttpStatusCode.OK, HttpMethod.Get, "/api/merchant/bookings", otherSeller.Owner.Token);
        Assert.DoesNotContain(bookingId, MvpApi.Ids(otherStoreBookings));

        Assert.Equal(HttpStatusCode.Forbidden, await _api.StatusAsync(HttpMethod.Get, $"/api/bookings/{bookingId}", seller.Owner.Token));
        Assert.Equal(HttpStatusCode.Unauthorized, await _api.StatusAsync(HttpMethod.Get, $"/api/bookings/{bookingId}", null));
    }

    // ---------- helpers

    private async Task<(string Admin, MvpApi.Seller Seller, Guid ActivityId)> BookableActivityAsync()
    {
        var admin = await _api.AdminAsync();
        var seller = await _api.ActiveStoreAsync(admin, Activities);
        var category = await _api.ActivityCategoryAsync(admin);
        var activityId = await _api.ApprovedActivityAsync(admin, seller, category, MvpApi.Unique("Snorkeling trip"));
        return (admin, seller, activityId);
    }

    private static object Booking(Guid bookableId, DateOnly date, int people) => new
    {
        bookableId,
        date = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        time = "09:00",
        people,
        options = (string[]?)null,
        notes = (string?)null,
    };

    private Task<JsonElement> BookAsync(MvpApi.Account customer, Guid bookableId, DateOnly date, int people, string key) =>
        _api.ExpectAsync(HttpStatusCode.OK, HttpMethod.Post, "/api/bookings", customer.Token, Booking(bookableId, date, people), key);
}
