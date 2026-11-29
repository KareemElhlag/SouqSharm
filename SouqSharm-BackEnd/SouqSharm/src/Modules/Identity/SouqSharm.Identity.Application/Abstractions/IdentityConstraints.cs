namespace SouqSharm.Identity.Application.Abstractions;

/// <summary>
/// Database names of the unique indexes the application reacts to (set by the EF configurations).
/// When two requests race, the database is the final judge: its violation is mapped back to EmailTaken/PhoneTaken.
/// </summary>
public static class IdentityConstraints
{
    public const string UniqueEmail = "ux_users_email";
    public const string UniquePhone = "ux_users_phone_number";
    public const string UniqueStoreNumber = "ux_stores_store_number";
}
