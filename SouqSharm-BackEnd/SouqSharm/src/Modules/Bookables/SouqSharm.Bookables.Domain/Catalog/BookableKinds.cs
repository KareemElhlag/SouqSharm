using SouqSharm.SharedKernel.Domain;

namespace SouqSharm.Bookables.Domain.Catalog;

public readonly record struct BookableId(Guid Value) : IStronglyTypedId<Guid>
{
    public static BookableId New() => new(Guid.CreateVersion7());

    public override string ToString() => Value.ToString();
}

public readonly record struct BookableCategoryId(Guid Value) : IStronglyTypedId<Guid>
{
    public static BookableCategoryId New() => new(Guid.CreateVersion7());

    public override string ToString() => Value.ToString();
}

/// <summary>The three kinds the module holds (plan decision: one module, one aggregate, typed details per kind).</summary>
public enum BookableKind
{
    Activity = 1,
    Course = 2,
    Service = 3,
}

/// <summary>What the price is for.</summary>
public enum PriceUnit
{
    PerPerson = 1,
    PerGroup = 2,
    PerHour = 3,
    PerCourse = 4,
    Fixed = 5,
}

/// <summary>Where it happens: at the store's place, online, or at the customer's.</summary>
public enum DeliveryMode
{
    OnSite = 1,
    Online = 2,
    AtCustomer = 3,
}

/// <summary>Which price units and delivery modes fit each kind, and the route segment of each kind.</summary>
public static class BookableRules
{
    public static bool Allows(this BookableKind kind, PriceUnit unit) => kind switch
    {
        BookableKind.Activity => unit is PriceUnit.PerPerson or PriceUnit.PerGroup,
        BookableKind.Course => unit is PriceUnit.PerCourse or PriceUnit.PerPerson,
        BookableKind.Service => unit is PriceUnit.PerHour or PriceUnit.Fixed,
        _ => false,
    };

    public static bool Allows(this BookableKind kind, DeliveryMode mode) => kind switch
    {
        BookableKind.Activity => mode == DeliveryMode.OnSite,
        BookableKind.Course => mode is DeliveryMode.OnSite or DeliveryMode.Online,
        BookableKind.Service => mode is DeliveryMode.OnSite or DeliveryMode.AtCustomer,
        _ => false,
    };

    /// <summary>"activities", "courses", "services" (the URL segment).</summary>
    public static string Segment(this BookableKind kind) => kind switch
    {
        BookableKind.Activity => "activities",
        BookableKind.Course => "courses",
        BookableKind.Service => "services",
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    /// <summary>Reads a URL segment or a kind name ("activities", "activity", "Course"…); null when unknown.</summary>
    public static BookableKind? Parse(string? value) => value?.Trim().ToUpperInvariant() switch
    {
        "ACTIVITIES" or "ACTIVITY" => BookableKind.Activity,
        "COURSES" or "COURSE" => BookableKind.Course,
        "SERVICES" or "SERVICE" => BookableKind.Service,
        _ => null,
    };
}
