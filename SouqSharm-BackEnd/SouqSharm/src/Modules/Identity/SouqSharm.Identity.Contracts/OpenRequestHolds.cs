namespace SouqSharm.Identity.Contracts;

public enum HoldSubject
{
    /// <summary>The requests a customer placed.</summary>
    Customer = 1,

    /// <summary>The requests made to a store.</summary>
    Store = 2,
}

/// <summary>Whose open requests: a customer's own (by user id) or a store's (by store id).</summary>
public sealed record HoldTarget(HoldSubject Subject, Guid Id)
{
    public static HoldTarget Customer(Guid userId) => new(HoldSubject.Customer, userId);

    public static HoldTarget Store(Guid storeId) => new(HoldSubject.Store, storeId);
}

/// <summary>
/// Puts open purchase and booking requests on hold while an account is suspended, and back when it is restored.
/// Implemented by Commerce (orders) and Bookables (bookings); called by Identity (customer suspended) and Stores (store
/// suspended with its owner), which never see those modules' domains. A caller inside its own transaction gets the
/// changes saved in that transaction (the implementations join it).
/// </summary>
public interface IOpenRequestHolds
{
    /// <summary>"orders" or "bookings" (for messages and the audit trail).</summary>
    string Kind { get; }

    /// <summary>Requests not finished yet (anything but delivered/completed or cancelled), on hold included.</summary>
    Task<int> CountOpenAsync(HoldTarget target, CancellationToken cancellationToken = default);

    /// <summary>Holds every request that can be held (orders: Requested, Contacted, Paid). Returns how many.</summary>
    Task<int> HoldAsync(HoldTarget target, string reason, Guid actorId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Puts every request on hold back to the status it had, except a request whose other party is still suspended
    /// (a customer's request to a suspended store, a store's request from a suspended customer): it stays on hold with
    /// its previous status kept, and the other party's restore releases it. Checked with <see cref="IHoldBlocker"/>.
    /// Returns how many were released.
    /// </summary>
    Task<int> ReleaseAsync(HoldTarget target, Guid actorId, CancellationToken cancellationToken = default);
}

/// <summary>
/// Tells whether a customer or a store is suspended right now, so a request held for two reasons (the buyer and the
/// store both suspended) is released only when both are back. Identity answers for customers, Stores for stores.
/// </summary>
public interface IHoldBlocker
{
    /// <summary>Which ids this blocker answers for.</summary>
    HoldSubject Subject { get; }

    /// <summary>The ids among <paramref name="ids"/> that are suspended now (unknown ids are not blocked).</summary>
    Task<IReadOnlySet<Guid>> BlockedAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default);
}

public static class HoldBlockers
{
    /// <summary>The other party of a request: the store for a customer's requests, the customer for a store's.</summary>
    public static HoldSubject OtherParty(this HoldTarget target)
    {
        ArgumentNullException.ThrowIfNull(target);
        return target.Subject == HoldSubject.Customer ? HoldSubject.Store : HoldSubject.Customer;
    }

    /// <summary>The ids of <paramref name="subject"/> that any registered blocker reports as suspended.</summary>
    public static async Task<IReadOnlySet<Guid>> BlockedAsync(
        this IEnumerable<IHoldBlocker> blockers,
        HoldSubject subject,
        IEnumerable<Guid> ids,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(blockers);
        ArgumentNullException.ThrowIfNull(ids);
        var distinct = ids.Distinct().ToArray();
        var blocked = new HashSet<Guid>();
        if (distinct.Length == 0)
        {
            return blocked;
        }

        foreach (var blocker in blockers.Where(b => b.Subject == subject))
        {
            blocked.UnionWith(await blocker.BlockedAsync(distinct, cancellationToken).ConfigureAwait(false));
        }

        return blocked;
    }
}
