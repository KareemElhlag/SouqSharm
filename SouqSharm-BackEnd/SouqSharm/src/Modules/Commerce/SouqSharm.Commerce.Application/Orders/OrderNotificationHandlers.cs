using SouqSharm.Commerce.Application.Abstractions;
using SouqSharm.Commerce.Domain.Notifications;
using SouqSharm.Commerce.Domain.Orders;
using SouqSharm.SharedServices.Contracts.Notifications;
using SouqSharm.Stores.Contracts;

namespace SouqSharm.Commerce.Application.Orders;

/// <summary>
/// The order notices as domain-event consumers (ADR-0014): a new request notifies the store owner, every status
/// change notifies the customer — after commit, through the transactional outbox, with the same templates and
/// parameters as the explicit calls. Hold and release keep their own templates (From/To OnHold), exactly as
/// OrderHolds sent them. The owner is read through Stores Contracts at dispatch time; a store without an owner
/// gets none. Redelivery never repeats a notice.
/// </summary>
internal sealed class OrderRequestedNotificationHandler(
    INotificationService notifications,
    IStoreDirectory stores) : DomainEventNotificationHandler<OrderRequested>(notifications)
{
    public override async Task HandleAsync(OrderRequested domainEvent, CancellationToken cancellationToken)
    {
        var store = await stores.GetAsync(domainEvent.StoreId, cancellationToken).ConfigureAwait(false);
        if (store?.OwnerUserId is { } owner)
        {
            await NotifyOnceAsync(
                domainEvent,
                new NotificationRequest(owner, CommerceNotifications.OrderRequested, new Dictionary<string, string>
                {
                    ["number"] = domainEvent.Number,
                }),
                cancellationToken).ConfigureAwait(false);
        }
    }
}

internal sealed class OrderStatusChangedNotificationHandler(
    INotificationService notifications,
    IOrderRequestRepository orders) : DomainEventNotificationHandler<OrderStatusChanged>(notifications)
{
    public override async Task HandleAsync(OrderStatusChanged domainEvent, CancellationToken cancellationToken)
    {
        var order = await orders.GetByIdAsync(domainEvent.OrderId, cancellationToken).ConfigureAwait(false);
        if (order is null)
        {
            return;
        }

        var (template, parameters) = domainEvent switch
        {
            { To: OrderStatus.OnHold } => (
                CommerceNotifications.OrderHeld,
                new Dictionary<string, string> { ["number"] = domainEvent.Number }),
            { From: OrderStatus.OnHold } => (
                CommerceNotifications.OrderResumed,
                new Dictionary<string, string> { ["number"] = domainEvent.Number, ["status"] = domainEvent.To.ToString() }),
            _ => (
                CommerceNotifications.OrderStatusChanged,
                new Dictionary<string, string> { ["number"] = domainEvent.Number, ["status"] = domainEvent.To.ToString() }),
        };
        await NotifyOnceAsync(
            domainEvent,
            new NotificationRequest(order.CustomerId, template, parameters),
            cancellationToken).ConfigureAwait(false);
    }
}
