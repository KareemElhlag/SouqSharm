using SouqSharm.Commerce.Application.Abstractions;
using SouqSharm.Commerce.Domain.Orders;
using SouqSharm.Identity.Contracts;
using SouqSharm.SharedKernel.Abstractions;

namespace SouqSharm.Commerce.Application.Orders;

/// <summary>
/// <see cref="IOpenRequestHolds"/> for purchase requests. Saves with SaveChanges only (no own transaction): called
/// inside the Identity or Stores transaction, Commerce joins it, so the account or store change and the holds commit
/// together. The stock stays reserved; the customer's hold/release notices are the OrderStatusChanged
/// consumer's job (ADR-0014), from the events stored with this save.
/// </summary>
public sealed class OrderHolds(
    IOrderRequestRepository orders,
    ICommerceUnitOfWork unitOfWork,
    IClock clock,
    IEnumerable<IHoldBlocker> blockers) : IOpenRequestHolds
{
    public const string ReleasedNote = "Account restored.";

    public string Kind => "orders";

    public Task<int> CountOpenAsync(HoldTarget target, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(target);
        var (customer, store) = Scope(target);
        return orders.CountOpenAsync(customer, store, cancellationToken);
    }

    public async Task<int> HoldAsync(HoldTarget target, string reason, Guid actorId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(target);
        var (customer, store) = Scope(target);
        var now = clock.UtcNow;
        var held = new List<OrderRequest>();
        foreach (var order in await orders.ListForHoldAsync(customer, store, onHold: false, cancellationToken).ConfigureAwait(false))
        {
            if (order.Hold(reason, actorId, now).IsSuccess)
            {
                held.Add(order);
            }
        }

        if (held.Count == 0)
        {
            return 0;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return held.Count;
    }

    public async Task<int> ReleaseAsync(HoldTarget target, Guid actorId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(target);
        var (customer, store) = Scope(target);
        var now = clock.UtcNow;
        var released = new List<OrderRequest>();
        var onHold = await orders.ListForHoldAsync(customer, store, onHold: true, cancellationToken).ConfigureAwait(false);

        // Held for two reasons: a request whose other party (its store, or its buyer) is still suspended stays on hold
        // with its previous status kept; that party's restore releases it.
        var other = target.OtherParty();
        var blocked = await blockers.BlockedAsync(
            other,
            onHold.Select(r => other == HoldSubject.Store ? r.StoreId : r.CustomerId),
            cancellationToken).ConfigureAwait(false);
        foreach (var order in onHold)
        {
            if (blocked.Contains(other == HoldSubject.Store ? order.StoreId : order.CustomerId))
            {
                continue;
            }

            if (order.Release(ReleasedNote, actorId, now).IsSuccess)
            {
                released.Add(order);
            }
        }

        if (released.Count == 0)
        {
            return 0;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return released.Count;
    }

    private static (Guid? Customer, Guid? Store) Scope(HoldTarget target) =>
        target.Subject == HoldSubject.Customer ? (target.Id, null) : (null, target.Id);
}
