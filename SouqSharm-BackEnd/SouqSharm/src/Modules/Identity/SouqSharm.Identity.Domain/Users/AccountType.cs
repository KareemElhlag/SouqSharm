namespace SouqSharm.Identity.Domain.Users;

/// <summary>Chosen at registration and never changes.</summary>
public enum AccountType
{
    /// <summary>Buys, requests services, may also be a job seeker.</summary>
    Individual = 1,

    /// <summary>Sells, offers services, rents — through its activities.</summary>
    Store = 2,

    /// <summary>Internal team: works on /api/admin with the permissions it was given.</summary>
    Staff = 3,

    /// <summary>
    /// Runs one store in the Stores module. Signs up alone; the team links the account to its store afterwards
    /// (one merchant, one store). Replaces <see cref="Store"/> once the legacy Identity store is removed.
    /// </summary>
    Merchant = 4,
}
