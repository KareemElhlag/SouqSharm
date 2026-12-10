using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SouqSharm.Api.Shared.Controllers;
using SouqSharm.Api.Shared.Security;
using SouqSharm.Bookables.Contracts;
using SouqSharm.Commerce.Contracts;
using SouqSharm.Identity.Contracts;
using SouqSharm.Listings.Contracts;
using SouqSharm.Reviews.Contracts;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Paging;
using SouqSharm.Stores.Contracts;

namespace SouqSharm.Api.Platform;

/// <summary>What the team still has to look at, per area. A section the staff member has no permission for is null.</summary>
public sealed record AdminDashboardSummary(
    DateTimeOffset GeneratedAtUtc,
    AdminStoresSection? Stores,
    AdminCatalogSection? Catalog,
    AdminRequestsSection? Requests,
    AdminRegistrationsSection? Registrations);

/// <param name="ByStatus">Draft, Active, Suspended, Closed.</param>
public sealed record AdminStoresSection(int PendingProfileEdits, int PendingMedia, IReadOnlyDictionary<string, int> ByStatus);

/// <param name="PendingBookables">Activities, courses and services waiting for review.</param>
public sealed record AdminCatalogSection(int PendingProducts, int PendingOffers, int PendingBookables);

/// <summary>Purchase and booking requests still Requested (not contacted yet).</summary>
public sealed record AdminRequestsSection(int RequestedOrders, int RequestedBookings);

/// <summary>New customer and merchant accounts in the last 7 days.</summary>
public sealed record AdminRegistrationsSection(DateTimeOffset SinceUtc, int Individuals, int Merchants);

/// <summary>One store's products by state on the team dashboard.</summary>
public sealed record AdminStoreProducts(Guid StoreId, string? StoreNumber, int Pending, int Approved, int Rejected, int Archived, int Total);

/// <summary>The merchant's own store at a glance. Everything but <paramref name="Linked"/> is null until a store is linked.</summary>
public sealed record MerchantDashboardSummary(
    DateTimeOffset GeneratedAtUtc,
    bool Linked,
    MerchantStoreSection? Store,
    MerchantListingsSection? Products,
    MerchantListingsSection? Bookables,
    MerchantRequestsSection? Requests,
    MerchantReviewsSection? Reviews);

public sealed record MerchantStoreSection(Guid Id, string Number, string Status, bool HasPendingProfileEdit, int PendingMedia);

/// <param name="ByState">Pending, Approved, Rejected, Archived.</param>
/// <param name="OutOfStock">Products only: not archived and total stock 0 (null for bookables).</param>
/// <param name="PendingOffers">Products only (null for bookables).</param>
public sealed record MerchantListingsSection(IReadOnlyDictionary<string, int> ByState, int? OutOfStock, int? PendingOffers);

public sealed record MerchantRequestsSection(int RequestedOrders, int RequestedBookings);

/// <summary>Reviews on the store and its listings: written in the last 7 days, and all that count.</summary>
public sealed record MerchantReviewsSection(DateTimeOffset SinceUtc, int New, int Total);

/// <summary>Team dashboard: one call, each module answers through its own small statistics contract.</summary>
[Route("api/admin/dashboard")]
[Authorize(Policy = AuthPolicies.Staff)]
public sealed class AdminDashboardController : ApiControllerBase
{
    [EndpointSummary("Team dashboard summary, by the caller's permissions.")]
    [EndpointDescription("Who: any staff member. Counts only, each section shown only to staff holding its permission (otherwise null): stores (stores.manage) with profile edits and photos waiting for review and stores per status; catalog (catalog.manage) with products, offers and activities/courses/services waiting for review; requests (orders.manage) with purchase and booking requests still Requested; registrations (users.manage) with new customer and merchant accounts in the last 7 days. Read-only, computed on each call from the modules' own tables.")]
    [HttpGet("summary")]
    [ProducesResponseType<AdminDashboardSummary>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Summary(
        [FromServices] IAuthorizationService authorization,
        [FromServices] IStoreStatistics stores,
        [FromServices] IListingStatistics listings,
        [FromServices] IBookableStatistics bookables,
        [FromServices] IOrderStatistics orders,
        [FromServices] IAccountStatistics accounts,
        [FromServices] IClock clock,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(authorization);
        ArgumentNullException.ThrowIfNull(stores);
        ArgumentNullException.ThrowIfNull(listings);
        ArgumentNullException.ThrowIfNull(bookables);
        ArgumentNullException.ThrowIfNull(orders);
        ArgumentNullException.ThrowIfNull(accounts);
        ArgumentNullException.ThrowIfNull(clock);

        async Task<bool> Can(string permission) =>
            (await authorization.AuthorizeAsync(User, RequirePermissionAttribute.PolicyFor(permission))).Succeeded;

        var now = clock.UtcNow;
        AdminStoresSection? storesSection = null;
        if (await Can(StaffPermissions.StoresManage))
        {
            var counts = await stores.TeamAsync(cancellationToken);
            storesSection = new AdminStoresSection(counts.PendingProfileEdits, counts.PendingMedia, counts.ByStatus);
        }

        AdminCatalogSection? catalog = null;
        if (await Can(StaffPermissions.CatalogManage))
        {
            var products = await listings.TeamAsync(cancellationToken);
            var services = await bookables.TeamAsync(cancellationToken);
            catalog = new AdminCatalogSection(products.PendingProducts, products.PendingOffers, services.PendingBookables);
        }

        AdminRequestsSection? requests = null;
        if (await Can(StaffPermissions.OrdersManage))
        {
            requests = new AdminRequestsSection(
                await orders.RequestedAsync(cancellationToken),
                (await bookables.TeamAsync(cancellationToken)).RequestedBookings);
        }

        AdminRegistrationsSection? registrations = null;
        if (await Can(StaffPermissions.UsersManage))
        {
            var since = now.AddDays(-7);
            var counts = await accounts.RegistrationsSinceAsync(since, cancellationToken);
            registrations = new AdminRegistrationsSection(since, counts.Individuals, counts.Merchants);
        }

        return Ok(new AdminDashboardSummary(now, storesSection, catalog, requests, registrations));
    }

    [EndpointSummary("Product counts by store and state.")]
    [EndpointDescription("Who: staff with catalog.manage. For each store that has products: how many are Pending, Approved and Rejected (not archived), Archived, and the total, with the store number. Stores in store-id order, paged (pageSize max 100). Counts only: no export and no services report.")]
    [HttpGet("products-by-store")]
    [RequirePermission(StaffPermissions.CatalogManage)]
    [ProducesResponseType<PagedList<AdminStoreProducts>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> ProductsByStore(
        [FromQuery] int page,
        [FromQuery] int pageSize,
        [FromServices] IListingStatistics listings,
        [FromServices] IStoreDirectory stores,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(listings);
        ArgumentNullException.ThrowIfNull(stores);
        var request = new PageRequest(Math.Max(page, 1), pageSize <= 0 ? PageRequest.DefaultPageSize : pageSize);
        var counts = await listings.ProductsByStoreAsync(request, cancellationToken);
        var numbers = (await stores.GetManyAsync(counts.Items.Select(c => c.StoreId).ToList(), cancellationToken))
            .ToDictionary(s => s.StoreId, s => s.StoreNumber);
        return Ok(counts.Map(c => new AdminStoreProducts(c.StoreId, numbers.GetValueOrDefault(c.StoreId), c.Pending, c.Approved, c.Rejected, c.Archived, c.Total)));
    }
}

/// <summary>Merchant dashboard: always the store linked to the signed-in account, never one from the URL.</summary>
[Route("api/merchant/dashboard")]
[Authorize(Policy = AuthPolicies.Merchant)]
public sealed class MerchantDashboardController : ApiControllerBase
{
    [EndpointSummary("Merchant dashboard summary for my store.")]
    [EndpointDescription("Who: merchants. Counts for the store linked to the signed-in account only (no store id is accepted): the store's number and status with any profile edit or photos waiting for the team; products by approval state (Pending, Approved, Rejected, Archived) with the ones out of stock and offers waiting; activities, courses and services by approval state; purchase and booking requests still Requested; reviews written in the last 7 days and in total. Before a store is linked, linked is false and the sections are null.")]
    [HttpGet("summary")]
    [ProducesResponseType<MerchantDashboardSummary>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Summary(
        [FromServices] IStoreDirectory directory,
        [FromServices] IStoreStatistics stores,
        [FromServices] IListingStatistics listings,
        [FromServices] IBookableStatistics bookables,
        [FromServices] IOrderStatistics orders,
        [FromServices] IReviewStatistics reviews,
        [FromServices] IClock clock,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(directory);
        ArgumentNullException.ThrowIfNull(stores);
        ArgumentNullException.ThrowIfNull(listings);
        ArgumentNullException.ThrowIfNull(bookables);
        ArgumentNullException.ThrowIfNull(orders);
        ArgumentNullException.ThrowIfNull(reviews);
        ArgumentNullException.ThrowIfNull(clock);

        var now = clock.UtcNow;
        var store = await directory.GetByOwnerAsync(User.UserId(), cancellationToken);
        if (store is null)
        {
            return Ok(new MerchantDashboardSummary(now, false, null, null, null, null, null));
        }

        var own = await stores.StoreAsync(store.StoreId, cancellationToken);
        var products = await listings.StoreAsync(store.StoreId, cancellationToken);
        var services = await bookables.StoreAsync(store.StoreId, cancellationToken);
        var requested = await orders.RequestedForStoreAsync(store.StoreId, cancellationToken);
        var since = now.AddDays(-7);
        var reviewCounts = await reviews.StoreAsync(store.StoreId, since, cancellationToken);

        return Ok(new MerchantDashboardSummary(
            now,
            true,
            new MerchantStoreSection(store.StoreId, store.StoreNumber, store.State.ToString(), own.HasPendingProfileEdit, own.PendingMedia),
            new MerchantListingsSection(products.ProductsByState, products.OutOfStock, products.PendingOffers),
            new MerchantListingsSection(services.ByState, null, null),
            new MerchantRequestsSection(requested, services.RequestedBookings),
            new MerchantReviewsSection(since, reviewCounts.New, reviewCounts.Total)));
    }
}
