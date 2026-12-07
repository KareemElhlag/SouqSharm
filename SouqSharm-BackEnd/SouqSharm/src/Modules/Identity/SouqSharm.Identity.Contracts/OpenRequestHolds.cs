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

    /// <summary>Puts every request on hold back to the status it had. Returns how many.</summary>
    Task<int> ReleaseAsync(HoldTarget target, Guid actorId, CancellationToken cancellationToken = default);
}
