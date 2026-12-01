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
}
