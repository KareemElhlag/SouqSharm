namespace SouqSharm.Identity.Domain.Stores;

/// <summary>
/// Store lifecycle (docs/build/06-identity-module.md):
/// Draft → PendingVerification → Active | Rejected; Rejected → PendingVerification;
/// Active ⇄ Suspended; any → Closed.
/// </summary>
public enum StoreVerificationStatus
{
    Draft = 1,
    PendingVerification = 2,
    Active = 3,
    Rejected = 4,
    Suspended = 5,
    Closed = 6,
}
