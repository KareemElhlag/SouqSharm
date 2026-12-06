namespace SouqSharm.Stores.Domain.Stores;

/// <summary>Draft → Active ⇄ Suspended; any of them → Closed (final). Changed only through <see cref="Store"/>.</summary>
public enum StoreStatus
{
    Draft = 1,
    Active = 2,
    Suspended = 3,
    Closed = 4,
}

/// <summary>A user's role in a store. v1: one Owner per store; staff roles come later without changing the shape.</summary>
public enum StoreRole
{
    Owner = 1,
}

/// <summary>What a store may publish (decision 5). Defaults come from the category; the team can change them.</summary>
[Flags]
public enum StoreCapabilities
{
    None = 0,
    Products = 1,
    Services = 2,
    Activities = 4,
    Trips = 8,
    Hotels = 16,
    Restaurants = 32,

    /// <summary>Courses (diving, languages, training): published in the Bookables module.</summary>
    Courses = 64,
}

public static class StoreCapabilitiesExtensions
{
    public const StoreCapabilities All = StoreCapabilities.Products | StoreCapabilities.Services | StoreCapabilities.Activities
        | StoreCapabilities.Trips | StoreCapabilities.Hotels | StoreCapabilities.Restaurants | StoreCapabilities.Courses;

    /// <summary>Only known flags (no stray bits from a bad request).</summary>
    public static bool IsValid(this StoreCapabilities capabilities) => (capabilities & ~All) == 0;

    /// <summary>True when every flag of <paramref name="required"/> is present (and at least one is asked for).</summary>
    public static bool Allows(this StoreCapabilities capabilities, StoreCapabilities required) =>
        required != StoreCapabilities.None && (capabilities & required) == required;
}
