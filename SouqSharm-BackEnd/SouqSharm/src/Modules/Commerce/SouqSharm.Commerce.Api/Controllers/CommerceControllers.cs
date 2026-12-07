using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using SouqSharm.Api.Shared.Controllers;
using SouqSharm.Api.Shared.Security;
using SouqSharm.Commerce.Application.Abstractions;
using SouqSharm.Commerce.Application.Carts;
using SouqSharm.Commerce.Application.Checkout;
using SouqSharm.Commerce.Application.Orders;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Messaging;
using SouqSharm.SharedKernel.Paging;

namespace SouqSharm.Commerce.Api.Controllers;

/// <summary>Shared helpers for the Commerce controllers.</summary>
public abstract class CommerceControllerBase : ApiControllerBase
{
    protected Guid Me => User.UserId();

    protected static int PageOf(int page) => Math.Max(page, 1);

    protected static int SizeOf(int pageSize) => pageSize <= 0 ? PageRequest.DefaultPageSize : pageSize;
}

/// <summary>The customer's cart (physical products; items from several stores).</summary>
[Route("api/cart")]
[Authorize(Policy = AuthPolicies.Individual)]
public sealed class CartController : CommerceControllerBase
{
    /// <summary>Lines with today's prices (PriceChanged flags a difference from what the customer saw) and a total per store.</summary>
    [EndpointSummary("Get my cart.")]
    [EndpointDescription("Who: individual customers. Lines with today's prices, flags (price changed, not available) and totals per store.")]
    [HttpGet]
    [ProducesResponseType<CartView>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Get([FromServices] IQueryHandler<GetCartQuery, CartView> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);
        return FromResult(await handler.HandleAsync(new GetCartQuery(Me), cancellationToken), cart => Ok(cart));
    }

    [EndpointSummary("Add a product to my cart.")]
    [EndpointDescription("Who: individual customers. Physical products only, with an optional variant and extras; quantity 1–99 per line, at most 50 lines. The unit price seen is kept to detect price changes at checkout. Body example: {\"productId\":\"…\",\"variantId\":null,\"extraIds\":[],\"quantity\":2}.")]
    [HttpPost("lines")]
    [ProducesResponseType<CartLineCreated>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Add(CartLineBody body, [FromServices] ICommandHandler<AddToCartCommand, Guid> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(handler);
        var result = await handler.HandleAsync(new AddToCartCommand(Me, body.ProductId, body.VariantId, body.ExtraIds, body.Quantity), cancellationToken);
        return FromResult(result, id => Created("/api/cart", new CartLineCreated(id)));
    }

    [EndpointSummary("Change a cart line's quantity.")]
    [EndpointDescription("Who: individual customers. Quantity 1–99; the product must still be available.")]
    [HttpPut("lines/{lineId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Change(Guid lineId, QuantityBody body, [FromServices] ICommandHandler<ChangeCartLineCommand> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(handler);
        return FromResult(await handler.HandleAsync(new ChangeCartLineCommand(Me, lineId, body.Quantity), cancellationToken));
    }

    [EndpointSummary("Remove a cart line.")]
    [EndpointDescription("Who: individual customers.")]
    [HttpDelete("lines/{lineId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Remove(Guid lineId, [FromServices] ICommandHandler<RemoveCartLineCommand> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);
        return FromResult(await handler.HandleAsync(new RemoveCartLineCommand(Me, lineId), cancellationToken));
    }
}

/// <summary>
/// Turns the cart (or the chosen lines) into one purchase request per store, takes the stock and returns the WhatsApp
/// link to the team. Needs a verified account (money). Send the same Idempotency-Key again to get the same answer.
/// </summary>
[Route("api/checkout")]
[Authorize(Policy = AuthPolicies.Individual)]
[Authorize(Policy = AuthPolicies.Verified)]
public sealed class CheckoutController : CommerceControllerBase
{
    public const string IdempotencyHeader = "Idempotency-Key";

    [EndpointSummary("Turn my cart into purchase requests.")]
    [EndpointDescription("Who: individual customers with a verified account. Header Idempotency-Key is required; the same key returns the same requests. Optional body {\"lineIds\":[…]} to check out some lines only. If a price changed the cart is repriced and the call answers 409 so the customer can review. Creates one purchase request per store (status Requested), takes the stock (all or nothing), clears those lines and returns the request numbers with a WhatsApp link to the team. No online payment. Requests left in Requested past the configured expiry (default 48 h) are cancelled by a background job and their stock goes back. Each store owner gets an in-app notice of the new request (COM.Order.Requested); the customer gets one for every later status change, the automatic expiry included (COM.Order.StatusChanged).")]
    [HttpPost]
    [ProducesResponseType<CheckoutResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Checkout(
        [FromHeader(Name = IdempotencyHeader)] string? idempotencyKey,
        CheckoutBody? body,
        [FromServices] ICommandHandler<CheckoutCommand, CheckoutResponse> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);
        var result = await handler.HandleAsync(new CheckoutCommand(Me, idempotencyKey, body?.LineIds), cancellationToken);
        return FromResult(result, response => Ok(response));
    }
}

/// <summary>The customer's purchase requests.</summary>
[Route("api/orders")]
[Authorize(Policy = AuthPolicies.Individual)]
public sealed class MyOrdersController : CommerceControllerBase
{
    [EndpointSummary("List my purchase requests.")]
    [EndpointDescription("Who: individual customers. The customer's requests, newest first.")]
    [HttpGet]
    [ProducesResponseType<PagedList<OrderListItem>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> List([FromQuery] int page, [FromQuery] int pageSize, [FromServices] IQueryHandler<ListMyOrdersQuery, PagedList<OrderListItem>> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);
        return FromResult(await handler.HandleAsync(new ListMyOrdersQuery(Me, PageOf(page), SizeOf(pageSize)), cancellationToken), list => Ok(list));
    }

    [EndpointSummary("Get one of my purchase requests.")]
    [EndpointDescription("Who: individual customers. Lines, totals, status and status history. Another customer's request answers 404.")]
    [HttpGet("{id:guid}")]
    [ProducesResponseType<OrderDetails>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Get(Guid id, [FromServices] IQueryHandler<GetMyOrderQuery, OrderDetails> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);
        return FromResult(await handler.HandleAsync(new GetMyOrderQuery(Me, id), cancellationToken), order => Ok(order));
    }
}

/// <summary>The merchant's store requests (read only: the team handles the requests).</summary>
[Route("api/merchant/orders")]
[Authorize(Policy = AuthPolicies.Merchant)]
public sealed class MerchantOrdersController : CommerceControllerBase
{
    [EndpointSummary("List purchase requests for my store.")]
    [EndpointDescription("Who: merchants. Read-only; optional status filter (Requested, Contacted, Paid, Shipped, Delivered, Cancelled). OnHold marks requests paused while an account is suspended.")]
    [HttpGet]
    [ProducesResponseType<PagedList<OrderListItem>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> List([FromQuery] string? status, [FromQuery] int page, [FromQuery] int pageSize, [FromServices] IQueryHandler<ListStoreOrdersQuery, PagedList<OrderListItem>> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);
        return FromResult(await handler.HandleAsync(new ListStoreOrdersQuery(Me, status, PageOf(page), SizeOf(pageSize)), cancellationToken), list => Ok(list));
    }

    [EndpointSummary("Get one purchase request for my store.")]
    [EndpointDescription("Who: merchants. Read-only. Another store's request answers 404.")]
    [HttpGet("{id:guid}")]
    [ProducesResponseType<OrderDetails>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Get(Guid id, [FromServices] IQueryHandler<GetStoreOrderQuery, OrderDetails> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);
        return FromResult(await handler.HandleAsync(new GetStoreOrderQuery(Me, id), cancellationToken), order => Ok(order));
    }
}

/// <summary>Team: every purchase request, and moving it forward (Contacted, Paid, Shipped, Delivered) or cancelling it.</summary>
[Route("api/admin/order-requests")]
[RequirePermission(StaffPermissions.OrdersManage)]
public sealed class AdminOrdersController : CommerceControllerBase
{
    [EndpointSummary("Search purchase requests (team).")]
    [EndpointDescription("Who: staff with orders.manage. Filters: status, store, number and a creation date range; paged. status=OnHold lists the requests paused while an account is suspended.")]
    [HttpGet]
    [ProducesResponseType<PagedList<OrderListItem>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> List(
        [FromQuery] string? status,
        [FromQuery] Guid? storeId,
        [FromQuery] string? number,
        [FromQuery] DateTimeOffset? from,
        [FromQuery] DateTimeOffset? to,
        [FromQuery] int page,
        [FromQuery] int pageSize,
        [FromServices] IQueryHandler<ListOrdersQuery, PagedList<OrderListItem>> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);
        var query = new ListOrdersQuery(new OrderFilter(status, storeId, number, from, to), PageOf(page), SizeOf(pageSize));
        return FromResult(await handler.HandleAsync(query, cancellationToken), list => Ok(list));
    }

    [EndpointSummary("Get one purchase request (team).")]
    [EndpointDescription("Who: staff with orders.manage. Full request with customer, lines and status history.")]
    [HttpGet("{id:guid}")]
    [ProducesResponseType<OrderDetails>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Get(Guid id, [FromServices] IQueryHandler<GetOrderQuery, OrderDetails> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);
        return FromResult(await handler.HandleAsync(new GetOrderQuery(id), cancellationToken), order => Ok(order));
    }

    /// <summary>Status: Contacted, Paid, Shipped, Delivered or Cancelled (Cancelled needs a note as the reason; the stock goes back).</summary>
    [EndpointSummary("Move a purchase request to its next status.")]
    [EndpointDescription("Who: staff with orders.manage. Forward only: Requested → Contacted → Paid → Shipped → Delivered (steps can be skipped, never go back). Cancelled is allowed until Shipped and needs a reason; the stock goes back. Optional note up to 1000 characters, kept in the history. Body example: {\"status\":\"Contacted\",\"note\":\"Called the customer\"}. Notifies the customer in the app (COM.Order.StatusChanged). A request On Hold cannot move until the account is restored (409), but it can be Cancelled; OnHold itself is not a status the team can set.")]
    [HttpPost("{id:guid}/status")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ChangeStatus(Guid id, StatusBody body, [FromServices] ICommandHandler<ChangeOrderStatusCommand> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(handler);
        return FromResult(await handler.HandleAsync(new ChangeOrderStatusCommand(id, body.Status, body.Note, Me), cancellationToken));
    }
}

public sealed record CartLineBody(Guid ProductId, Guid? VariantId, IReadOnlyList<Guid>? ExtraIds, int Quantity);

public sealed record CartLineCreated(Guid LineId);

public sealed record QuantityBody(int Quantity);

/// <param name="LineIds">Buy only these cart lines (empty = the whole cart).</param>
public sealed record CheckoutBody(IReadOnlyList<Guid>? LineIds);

public sealed record StatusBody(string Status, string? Note);
