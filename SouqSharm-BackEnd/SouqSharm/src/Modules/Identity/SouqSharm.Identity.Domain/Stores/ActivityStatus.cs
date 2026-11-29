namespace SouqSharm.Identity.Domain.Stores;

/// <summary>Draft → PendingApproval → Active | Rejected; Active ⇄ Suspended.</summary>
public enum ActivityStatus
{
    Draft = 1,
    PendingApproval = 2,
    Active = 3,
    Rejected = 4,
    Suspended = 5,
}
