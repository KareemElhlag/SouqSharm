namespace SouqSharm.Identity.Domain.Users;

/// <summary>Account-level status (can the person sign in at all). Lockout is separate and temporary.</summary>
public enum UserStatus
{
    Active = 1,
    Suspended = 2,
    Closed = 3,
}
