using System.Data.Common;
using System.Text.Json;
using System.Text.RegularExpressions;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Infrastructure.Settings;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Api.Platform;

/// <summary>The only keys platform.settings may hold. Secrets (JWT keys, signing keys, SMTP) are never among them.</summary>
public static class PlatformSettingKeys
{
    public const string WhatsAppNumber = "whatsapp.number";
    public const string OrderMessageTemplates = "orders.messageTemplates";
    public const string BookingMessageTemplates = "bookings.messageTemplates";
    public const string Languages = "platform.languages";

    public static IReadOnlyList<string> All { get; } = [WhatsAppNumber, OrderMessageTemplates, BookingMessageTemplates, Languages];

    /// <summary>The names the API uses for each key (body of PUT, reset list).</summary>
    public static IReadOnlyDictionary<string, string> ByApiName { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["whatsAppNumber"] = WhatsAppNumber,
        ["orderMessageTemplates"] = OrderMessageTemplates,
        ["bookingMessageTemplates"] = BookingMessageTemplates,
        ["languages"] = Languages,
    };
}

/// <summary>
/// The overrides in memory (singleton): read on every request without touching the database. Replaced after every
/// update on this server and refreshed from the database every minute (other servers).
/// </summary>
public sealed class PlatformSettingsCache : IPlatformSettingsOverrides
{
    private PlatformSettingsSnapshot _current = PlatformSettingsSnapshot.Empty;

    public PlatformSettingsSnapshot Current => Volatile.Read(ref _current);

    public void Replace(IReadOnlyDictionary<string, StoredSetting> stored)
    {
        ArgumentNullException.ThrowIfNull(stored);
        Volatile.Write(ref _current, PlatformSettingValues.Snapshot(stored));
    }
}

/// <summary>JSON ↔ values of the known keys.</summary>
internal static class PlatformSettingValues
{
    public static PlatformSettingsSnapshot Snapshot(IReadOnlyDictionary<string, StoredSetting> stored) => new(
        Read<string>(stored, PlatformSettingKeys.WhatsAppNumber),
        Read<Dictionary<string, string>>(stored, PlatformSettingKeys.OrderMessageTemplates),
        Read<Dictionary<string, string>>(stored, PlatformSettingKeys.BookingMessageTemplates),
        Read<List<string>>(stored, PlatformSettingKeys.Languages));

    public static string Json<T>(T value) => JsonSerializer.Serialize(value);

    /// <summary>A value that does not parse (edited by hand in the database) counts as not set.</summary>
    private static T? Read<T>(IReadOnlyDictionary<string, StoredSetting> stored, string key)
        where T : class
    {
        if (!stored.TryGetValue(key, out var row))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<T>(row.Value);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

/// <summary>
/// <see cref="ISupportedLanguages"/> backed by the runtime setting (platform.languages), else Platform:Languages from
/// appsettings. Replaces the fixed list, so every module (approvals, profile, errors) sees a change at once.
/// </summary>
internal sealed class PlatformLanguages(IPlatformSettingsOverrides overrides, SupportedLanguages configured) : ISupportedLanguages
{
    public IReadOnlyList<LanguageCode> All =>
        overrides.Current.Languages is { Count: > 0 } codes ? SupportedLanguages.From(codes).All : configured.All;

    public bool IsSupported(LanguageCode language) => All.Contains(language);
}

/// <summary>Loads the overrides at start and every minute. A missing table (migration not applied yet) keeps the appsettings values.</summary>
internal sealed partial class PlatformSettingsRefresher(
    IServiceScopeFactory scopes,
    PlatformSettingsCache cache,
    ILogger<PlatformSettingsRefresher> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await RefreshAsync(stoppingToken).ConfigureAwait(false);
        using var timer = new PeriodicTimer(Interval);
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
        {
            await RefreshAsync(stoppingToken).ConfigureAwait(false);
        }
    }

    private async Task RefreshAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var stored = await scope.ServiceProvider.GetRequiredService<PlatformSettingsStore>().LoadAsync(cancellationToken).ConfigureAwait(false);
            cache.Replace(stored);
        }
        catch (Exception exception) when (exception is DbException or InvalidOperationException && exception is not OperationCanceledException)
        {
            LogRefreshFailed(logger, exception);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Platform settings could not be loaded; the appsettings values stay in use.")]
    private static partial void LogRefreshFailed(ILogger logger, Exception exception);
}

public sealed record SettingValue<T>(T Value, string Source, DateTimeOffset? UpdatedAtUtc, Guid? UpdatedBy);

/// <summary>GET /api/admin/settings: every runtime setting with its effective value and where it comes from.</summary>
public sealed record PlatformSettingsResponse(
    SettingValue<string?> WhatsAppNumber,
    SettingValue<IReadOnlyDictionary<string, string>> OrderMessageTemplates,
    SettingValue<IReadOnlyDictionary<string, string>> BookingMessageTemplates,
    SettingValue<IReadOnlyList<string>> Languages,
    IReadOnlyList<string> SupportedLanguages);

/// <summary>PUT /api/admin/settings: null leaves a setting as it is; <paramref name="Reset"/> removes the stored value (back to appsettings).</summary>
public sealed record UpdatePlatformSettingsBody(
    string? WhatsAppNumber,
    IReadOnlyDictionary<string, string>? OrderMessageTemplates,
    IReadOnlyDictionary<string, string>? BookingMessageTemplates,
    IReadOnlyList<string>? Languages,
    IReadOnlyList<string>? Reset);

/// <summary>Reads, validates and stores the runtime settings; every change is audited (old and new value).</summary>
public sealed partial class PlatformSettingsService(
    PlatformSettingsStore store,
    PlatformSettingsCache cache,
    IConfiguration configuration,
    IAuditLog audit)
{
    public const int MaxTemplateLength = 1000;
    public const string AuditAction = "platform.settings.updated";

    /// <summary>Languages with texts in every catalog (errors, notifications): the only ones that can be enabled.</summary>
    public static IReadOnlyList<string> Supported { get; } = [.. LanguageCode.Defaults.Select(l => l.Code)];

    private static readonly string[] OrderPlaceholders = ["{name}", "{orders}"];
    private static readonly string[] BookingPlaceholders = ["{name}", "{bookings}"];

    public async Task<PlatformSettingsResponse> GetAsync(CancellationToken cancellationToken)
    {
        var stored = await store.LoadAsync(cancellationToken).ConfigureAwait(false);
        var current = PlatformSettingValues.Snapshot(stored);

        return new PlatformSettingsResponse(
            Value(stored, PlatformSettingKeys.WhatsAppNumber, current.WhatsAppNumber, configuration["Commerce:WhatsAppNumber"]),
            Value(stored, PlatformSettingKeys.OrderMessageTemplates, current.OrderMessageTemplates, Templates("Commerce")),
            Value(stored, PlatformSettingKeys.BookingMessageTemplates, current.BookingMessageTemplates, Templates("Bookables")),
            Value(stored, PlatformSettingKeys.Languages, current.Languages, ConfiguredLanguages()),
            Supported);
    }

    public async Task<Result<PlatformSettingsResponse>> UpdateAsync(UpdatePlatformSettingsBody body, Guid actorId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        var changes = new Dictionary<string, string?>(StringComparer.Ordinal);

        foreach (var name in body.Reset ?? [])
        {
            if (!PlatformSettingKeys.ByApiName.TryGetValue(name?.Trim() ?? string.Empty, out var key))
            {
                return PlatformErrors.ResetUnknown(PlatformSettingKeys.ByApiName.Keys);
            }

            changes[key] = null;
        }

        if (body.WhatsAppNumber is not null)
        {
            var number = body.WhatsAppNumber.Trim();
            if (!WhatsApp().IsMatch(number))
            {
                return PlatformErrors.WhatsAppInvalid;
            }

            changes[PlatformSettingKeys.WhatsAppNumber] = PlatformSettingValues.Json(number);
        }

        if (body.OrderMessageTemplates is not null)
        {
            var templates = CheckTemplates(body.OrderMessageTemplates, OrderPlaceholders, "orderMessageTemplates");
            if (templates.IsFailure)
            {
                return templates.Error;
            }

            changes[PlatformSettingKeys.OrderMessageTemplates] = PlatformSettingValues.Json(templates.Value);
        }

        if (body.BookingMessageTemplates is not null)
        {
            var templates = CheckTemplates(body.BookingMessageTemplates, BookingPlaceholders, "bookingMessageTemplates");
            if (templates.IsFailure)
            {
                return templates.Error;
            }

            changes[PlatformSettingKeys.BookingMessageTemplates] = PlatformSettingValues.Json(templates.Value);
        }

        if (body.Languages is not null)
        {
            var codes = body.Languages.Select(l => l?.Trim().ToLowerInvariant() ?? string.Empty).Distinct(StringComparer.Ordinal).ToList();
            if (codes.Count == 0 || codes.Any(c => !Supported.Contains(c, StringComparer.Ordinal)))
            {
                return PlatformErrors.LanguagesInvalid(Supported);
            }

            changes[PlatformSettingKeys.Languages] = PlatformSettingValues.Json(codes);
        }

        if (changes.Count > 0)
        {
            var before = await store.LoadAsync(cancellationToken).ConfigureAwait(false);

            // The row changes are audited with old and new values by the audit trail; this event names the keys.
            await store.SaveAsync(changes, actorId, cancellationToken).ConfigureAwait(false);
            var after = await store.LoadAsync(cancellationToken).ConfigureAwait(false);
            cache.Replace(after);

            var details = new Dictionary<string, string?>(StringComparer.Ordinal);
            foreach (var key in changes.Keys)
            {
                details[key + ".old"] = before.TryGetValue(key, out var old) ? old.Value : null;
                details[key + ".new"] = after.TryGetValue(key, out var updated) ? updated.Value : null;
            }

            await audit.RecordAsync(AuditAction, "PlatformSetting", string.Join(",", changes.Keys), details, cancellationToken: cancellationToken).ConfigureAwait(false);
        }

        return await GetAsync(cancellationToken).ConfigureAwait(false);
    }

    private static Result<Dictionary<string, string>> CheckTemplates(IReadOnlyDictionary<string, string> templates, string[] placeholders, string field)
    {
        var clean = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (language, text) in templates)
        {
            var code = language?.Trim().ToLowerInvariant() ?? string.Empty;
            var message = text?.Trim() ?? string.Empty;
            var used = Placeholder().Matches(message).Select(m => m.Value);
            if (!Supported.Contains(code, StringComparer.Ordinal)
                || message.Length == 0
                || message.Length > MaxTemplateLength
                || TextRules.HasUnsafeCharacters(message)
                || used.Any(p => !placeholders.Contains(p, StringComparer.Ordinal))
                || !message.Contains(placeholders[^1], StringComparison.Ordinal))
            {
                return Result.Failure<Dictionary<string, string>>(PlatformErrors.TemplateInvalid(field, placeholders, MaxTemplateLength));
            }

            clean[code] = message;
        }

        return clean;
    }

    private static SettingValue<T> Value<T>(IReadOnlyDictionary<string, StoredSetting> stored, string key, T? fromDatabase, T fallback)
    {
        if (fromDatabase is not null && stored.TryGetValue(key, out var row))
        {
            return new SettingValue<T>(fromDatabase, "database", row.UpdatedAtUtc, row.UpdatedBy);
        }

        return new SettingValue<T>(fallback, "appsettings", null, null);
    }

    private IReadOnlyDictionary<string, string> Templates(string section) =>
        configuration.GetSection($"{section}:MessageTemplates").GetChildren()
            .Where(c => !string.IsNullOrWhiteSpace(c.Value))
            .ToDictionary(c => c.Key, c => c.Value!, StringComparer.OrdinalIgnoreCase);

    private IReadOnlyList<string> ConfiguredLanguages() => ConfiguredLanguagesFrom(configuration).All.Select(l => l.Code).ToList();

    public static SupportedLanguages ConfiguredLanguagesFrom(IConfiguration configuration) =>
        SupportedLanguages.From(configuration.GetSection("Platform:Languages").Get<string[]>()
            ?? configuration["Platform:Languages"]?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

    /// <summary>+ then 8 to 15 digits, the first not 0 (E.164), no spaces.</summary>
    [GeneratedRegex(@"^\+[1-9][0-9]{7,14}$")]
    private static partial Regex WhatsApp();

    [GeneratedRegex(@"\{[^{}]*\}")]
    private static partial Regex Placeholder();
}
