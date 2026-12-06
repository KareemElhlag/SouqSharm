namespace SouqSharm.SharedKernel.Primitives;

/// <summary>
/// The platform's local time zone (setting <c>Platform:TimeZone</c>, IANA id, default Africa/Cairo). Times are stored
/// in UTC; this zone only decides what "today" and a local date/time mean for customers (bookings, lead times).
/// </summary>
public interface IPlatformTimeZone
{
    TimeZoneInfo Zone { get; }

    /// <summary>The local calendar day at <paramref name="utcNow"/>.</summary>
    DateOnly Today(DateTimeOffset utcNow);

    /// <summary>A local day and time as an instant (UTC offset of that day, daylight saving included).</summary>
    DateTimeOffset ToInstant(DateOnly day, TimeOnly time);
}

public sealed class PlatformTimeZone : IPlatformTimeZone
{
    public const string DefaultId = "Africa/Cairo";

    public PlatformTimeZone(TimeZoneInfo zone)
    {
        ArgumentNullException.ThrowIfNull(zone);
        Zone = zone;
    }

    /// <summary>Africa/Cairo.</summary>
    public static PlatformTimeZone Default { get; } = From(null);

    public TimeZoneInfo Zone { get; }

    /// <summary>An IANA (or Windows) id; empty means <see cref="DefaultId"/>. An unknown id fails at startup.</summary>
    public static PlatformTimeZone From(string? id)
    {
        var wanted = string.IsNullOrWhiteSpace(id) ? DefaultId : id.Trim();
        return TimeZoneInfo.TryFindSystemTimeZoneById(wanted, out var zone)
            ? new PlatformTimeZone(zone)
            : throw new InvalidOperationException($"Unknown time zone in Platform:TimeZone: '{wanted}'.");
    }

    public DateOnly Today(DateTimeOffset utcNow) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(utcNow, Zone).DateTime);

    public DateTimeOffset ToInstant(DateOnly day, TimeOnly time)
    {
        var local = day.ToDateTime(time, DateTimeKind.Unspecified);
        return new DateTimeOffset(local, Zone.GetUtcOffset(local));
    }
}
