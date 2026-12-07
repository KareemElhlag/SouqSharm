namespace SouqSharm.SharedKernel.Abstractions;

/// <summary>
/// Platform settings the team changed at runtime (GET/PUT /api/admin/settings, stored in schema "platform"). A null
/// value means "not set": the module keeps its appsettings value. Only values that are safe to change without a deploy
/// live here; secrets never do.
/// </summary>
/// <param name="WhatsAppNumber">The team's WhatsApp number in international format (+201001234567), for orders and bookings.</param>
/// <param name="OrderMessageTemplates">Purchase request message per language (iso code → text with {name} and {orders}).</param>
/// <param name="BookingMessageTemplates">Booking request message per language (iso code → text with {name} and {bookings}).</param>
/// <param name="Languages">The enabled languages (iso codes), at least one.</param>
public sealed record PlatformSettingsSnapshot(
    string? WhatsAppNumber,
    IReadOnlyDictionary<string, string>? OrderMessageTemplates,
    IReadOnlyDictionary<string, string>? BookingMessageTemplates,
    IReadOnlyList<string>? Languages)
{
    public static PlatformSettingsSnapshot Empty { get; } = new(null, null, null, null);
}

/// <summary>The current runtime overrides (kept in memory, refreshed from the database). Cheap to read on every request.</summary>
public interface IPlatformSettingsOverrides
{
    PlatformSettingsSnapshot Current { get; }
}

/// <summary>No overrides (hosts and tests without the settings store): every module uses its appsettings.</summary>
public sealed class NoPlatformSettingsOverrides : IPlatformSettingsOverrides
{
    public PlatformSettingsSnapshot Current => PlatformSettingsSnapshot.Empty;
}
