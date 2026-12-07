using SouqSharm.Commerce.Application.Abstractions;
using SouqSharm.Commerce.Application.Checkout;
using SouqSharm.Commerce.Domain.Errors;
using SouqSharm.Commerce.Domain.Orders;
using SouqSharm.Listings.Contracts;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Messaging;
using SouqSharm.SharedKernel.Paging;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;
using SouqSharm.SharedServices.Contracts.Notifications;
using SouqSharm.Stores.Contracts;

namespace SouqSharm.Commerce.Application.Orders;

/// <summary>
/// POST /api/admin/order-requests/{id}/status (orders.manage): "Contacted", "Paid", "Shipped", "Delivered" or
/// "Cancelled" (needs a note as the reason; the stock goes back).
/// </summary>
public sealed record ChangeOrderStatusCommand(Guid OrderId, string Status, string? Note, Guid ActorId) : ICommand;

/// <summary>Background job: cancels requests left in Requested past the expiry (Q9) and retries stock give-backs.</summary>
public sealed record ExpireStaleOrdersCommand(int Max = 100) : ICommand<int>;

public sealed record GetOrderQuery(Guid OrderId) : IQuery<OrderDetails>;

/// <summary>The customer's own request (others answer not found).</summary>
public sealed record GetMyOrderQuery(Guid CustomerId, Guid OrderId) : IQuery<OrderDetails>;

public sealed record ListMyOrdersQuery(Guid CustomerId, int Page = 1, int PageSize = 20) : IQuery<PagedList<OrderListItem>>;

/// <summary>Merchant read-only list of its store's requests (Q7).</summary>
public sealed record ListStoreOrdersQuery(Guid MerchantId, string? Status, int Page = 1, int PageSize = 20) : IQuery<PagedList<OrderListItem>>;

/// <summary>The merchant's view of one request of its store.</summary>
public sealed record GetStoreOrderQuery(Guid MerchantId, Guid OrderId) : IQuery<OrderDetails>;

public sealed record ListOrdersQuery(OrderFilter Filter, int Page = 1, int PageSize = 20) : IQuery<PagedList<OrderListItem>>;

public sealed record OrderDetails(
    Guid Id,
    string Number,
    Guid CheckoutId,
    Guid StoreId,
    string StoreNumber,
    Guid CustomerId,
    string CustomerName,
    string Status,
    string Currency,
    decimal Subtotal,
    decimal Discount,
    decimal Total,
    DateTimeOffset CreatedAtUtc,
    IReadOnlyList<OrderLineDetails> Lines,
    IReadOnlyList<OrderStatusEntry> History);

public sealed record OrderLineDetails(
    Guid ProductId,
    Guid? VariantId,
    IReadOnlyDictionary<string, string> Name,
    string? VariantLabel,
    IReadOnlyList<string> Extras,
    decimal UnitPrice,
    decimal UnitDiscount,
    decimal ExtrasUnitPrice,
    int Quantity,
    decimal Total);

public sealed record OrderStatusEntry(string? From, string To, string? Note, Guid? ActorId, DateTimeOffset AtUtc);

internal sealed class ChangeOrderStatusHandler(
    IOrderRequestRepository orders,
    IStockReservations reservations,
    ICommerceUnitOfWork unitOfWork,
    IClock clock,
    INotificationService notifications) : ICommandHandler<ChangeOrderStatusCommand>
{
    public async Task<Result> HandleAsync(ChangeOrderStatusCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (!Enum.TryParse<OrderStatus>(command.Status, ignoreCase: true, out var status) || !Enum.IsDefined(status) || status == OrderStatus.Requested)
        {
            return CommerceErrors.InvalidTransition("?", command.Status ?? string.Empty).ForField("status");
        }

        OrderRequest? changed = null;

        // One transaction: the new status and the notice to the customer commit together.
        var result = await unitOfWork.ExecuteInTransactionAsync<Result>(
            async ct =>
            {
                var order = await orders.GetByIdAsync(new OrderRequestId(command.OrderId), ct).ConfigureAwait(false);
                if (order is null)
                {
                    return CommerceErrors.OrderNotFound;
                }

                var moved = order.MoveTo(status, command.Note, command.ActorId, clock.UtcNow);
                if (moved.IsFailure)
                {
                    return moved;
                }

                // Two team members at once: the row version makes the second one 409.
                await unitOfWork.SaveChangesAsync(ct).ConfigureAwait(false);
                await OrderNotices.StatusChangedAsync(notifications, order, ct).ConfigureAwait(false);
                changed = order;
                return Result.Success();
            },
            new TransactionOptions { RetryOnConflict = false },
            cancellationToken).ConfigureAwait(false);

        // The stock goes back once the cancellation is committed (Listings; retried by the job if it fails).
        if (result.IsSuccess && status == OrderStatus.Cancelled && changed is not null)
        {
            await OrderRelease.ReleaseAsync(changed, reservations, unitOfWork, cancellationToken).ConfigureAwait(false);
        }

        return result;
    }
}

internal sealed class ExpireStaleOrdersHandler(
    IOrderRequestRepository orders,
    IStockReservations reservations,
    ICommerceSettings settings,
    ICommerceUnitOfWork unitOfWork,
    IClock clock,
    INotificationService notifications) : ICommandHandler<ExpireStaleOrdersCommand, int>
{
    public const string ExpiredReason = "Expired: no payment arranged in time.";

    public async Task<Result<int>> HandleAsync(ExpireStaleOrdersCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var config = await settings.GetAsync(cancellationToken).ConfigureAwait(false);
        var now = clock.UtcNow;
        var expired = 0;

        foreach (var order in await orders.ListStaleAsync(now - config.RequestedExpiry, command.Max, cancellationToken).ConfigureAwait(false))
        {
            if (!order.IsStale(now, config.RequestedExpiry))
            {
                continue;
            }

            // The cancellation and the notice to the customer commit together; then the stock goes back.
            var cancelled = await unitOfWork.ExecuteInTransactionAsync<Result>(
                async ct =>
                {
                    var done = order.Cancel(ExpiredReason, null, now);
                    if (done.IsFailure)
                    {
                        return done;
                    }

                    await unitOfWork.SaveChangesAsync(ct).ConfigureAwait(false);
                    await OrderNotices.StatusChangedAsync(notifications, order, ct).ConfigureAwait(false);
                    return Result.Success();
                },
                new TransactionOptions { RetryOnConflict = false, MaxRetries = 0 },
                cancellationToken).ConfigureAwait(false);
            if (cancelled.IsFailure)
            {
                // A failed transaction clears the tracked orders: stop here, the next run picks the rest up.
                break;
            }

            await OrderRelease.ReleaseAsync(order, reservations, unitOfWork, cancellationToken).ConfigureAwait(false);
            expired++;
        }

        foreach (var order in await orders.ListUnreleasedAsync(command.Max, cancellationToken).ConfigureAwait(false))
        {
            await OrderRelease.ReleaseAsync(order, reservations, unitOfWork, cancellationToken).ConfigureAwait(false);
        }

        return expired;
    }
}

/// <summary>Gives the stock of a cancelled request back; if Listings fails, the flag stays and the job retries.</summary>
internal static class OrderRelease
{
    public static async Task ReleaseAsync(OrderRequest order, IStockReservations reservations, ICommerceUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        if (order.StockReleased)
        {
            return;
        }

        var released = await reservations.ReleaseAsync(OrderStock.Lines(order), order.Number, cancellationToken).ConfigureAwait(false);
        if (released.IsSuccess)
        {
            order.MarkStockReleased();
            await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
    }
}

internal static class OrderViews
{
    public static OrderDetails Details(OrderRequest order) => new(
        order.Id.Value,
        order.Number,
        order.CheckoutId,
        order.StoreId,
        order.StoreNumber,
        order.CustomerId,
        order.CustomerName,
        order.Status.ToString(),
        order.Currency.Code,
        order.Subtotal.Amount,
        order.Discount.Amount,
        order.Total.Amount,
        order.CreatedAtUtc,
        order.Lines.Select(l => new OrderLineDetails(
            l.ProductId,
            l.VariantId,
            l.Name.Values.ToDictionary(p => p.Key.ToIsoCode(), p => p.Value),
            l.VariantLabel,
            l.Extras.Select(e => e.Name.Get(LanguageCode.English)).ToList(),
            l.UnitPrice.Amount,
            l.UnitDiscount.Amount,
            l.ExtrasUnitPrice.Amount,
            l.Quantity,
            l.Total.Amount)).ToList(),
        order.StatusLog.Select(c => new OrderStatusEntry(c.From?.ToString(), c.To.ToString(), c.Note, c.ActorId, c.AtUtc)).ToList());
}

internal sealed class GetOrderHandler(IOrderRequestRepository orders) : IQueryHandler<GetOrderQuery, OrderDetails>
{
    public async Task<Result<OrderDetails>> HandleAsync(GetOrderQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var order = await orders.GetByIdAsync(new OrderRequestId(query.OrderId), cancellationToken).ConfigureAwait(false);
        return order is null ? Result.Failure<OrderDetails>(CommerceErrors.OrderNotFound) : OrderViews.Details(order);
    }
}

internal sealed class GetMyOrderHandler(IOrderRequestRepository orders) : IQueryHandler<GetMyOrderQuery, OrderDetails>
{
    public async Task<Result<OrderDetails>> HandleAsync(GetMyOrderQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var order = await orders.GetByIdAsync(new OrderRequestId(query.OrderId), cancellationToken).ConfigureAwait(false);
        return order is null || order.CustomerId != query.CustomerId
            ? Result.Failure<OrderDetails>(CommerceErrors.OrderNotFound)
            : OrderViews.Details(order);
    }
}

internal sealed class GetStoreOrderHandler(IStoreDirectory stores, IOrderRequestRepository orders) : IQueryHandler<GetStoreOrderQuery, OrderDetails>
{
    public async Task<Result<OrderDetails>> HandleAsync(GetStoreOrderQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var store = await stores.GetByOwnerAsync(query.MerchantId, cancellationToken).ConfigureAwait(false);
        var order = await orders.GetByIdAsync(new OrderRequestId(query.OrderId), cancellationToken).ConfigureAwait(false);
        return store is null || order is null || order.StoreId != store.StoreId
            ? Result.Failure<OrderDetails>(CommerceErrors.OrderNotFound)
            : OrderViews.Details(order);
    }
}

internal sealed class ListMyOrdersHandler(IOrderQueries queries) : IQueryHandler<ListMyOrdersQuery, PagedList<OrderListItem>>
{
    public async Task<Result<PagedList<OrderListItem>>> HandleAsync(ListMyOrdersQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        return await queries.ListForCustomerAsync(query.CustomerId, new PageRequest(query.Page, query.PageSize), cancellationToken).ConfigureAwait(false);
    }
}

internal sealed class ListStoreOrdersHandler(IStoreDirectory stores, IOrderQueries queries) : IQueryHandler<ListStoreOrdersQuery, PagedList<OrderListItem>>
{
    public async Task<Result<PagedList<OrderListItem>>> HandleAsync(ListStoreOrdersQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var store = await stores.GetByOwnerAsync(query.MerchantId, cancellationToken).ConfigureAwait(false);
        if (store is null)
        {
            return CommerceErrors.OrderNotFound;
        }

        return await queries.ListForStoreAsync(store.StoreId, query.Status, new PageRequest(query.Page, query.PageSize), cancellationToken).ConfigureAwait(false);
    }
}

internal sealed class ListOrdersHandler(IOrderQueries queries) : IQueryHandler<ListOrdersQuery, PagedList<OrderListItem>>
{
    public async Task<Result<PagedList<OrderListItem>>> HandleAsync(ListOrdersQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        return await queries.ListAsync(query.Filter, new PageRequest(query.Page, query.PageSize), cancellationToken).ConfigureAwait(false);
    }
}
