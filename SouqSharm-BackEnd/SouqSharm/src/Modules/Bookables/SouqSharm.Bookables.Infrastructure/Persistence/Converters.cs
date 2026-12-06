using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using SouqSharm.Bookables.Domain.Bookings;
using SouqSharm.Bookables.Domain.Catalog;
using SouqSharm.Bookables.Domain.Details;
using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Bookables.Infrastructure.Persistence;

// Reading back re-runs the domain validation: a stored value that no longer passes it fails loudly.

internal sealed class BookableIdConverter() : ValueConverter<BookableId, Guid>(id => id.Value, value => new BookableId(value));

internal sealed class BookableCategoryIdConverter() : ValueConverter<BookableCategoryId, Guid>(id => id.Value, value => new BookableCategoryId(value));

internal sealed class BookingRequestIdConverter() : ValueConverter<BookingRequestId, Guid>(id => id.Value, value => new BookingRequestId(value));

/// <summary>{"source":"ar","name":{…},"description":{…},"highlights":[{…}]} in a jsonb column.</summary>
internal sealed class BookableContentConverter() : ValueConverter<BookableContent, string>(c => ToJson(c), json => FromJson(json))
{
    private static string ToJson(BookableContent content) => JsonSerializer.Serialize(new Stored(
        content.SourceLanguage.ToIsoCode(),
        Texts.ToIso(content.Name),
        content.Description is null ? null : Texts.ToIso(content.Description),
        content.Highlights.Select(Texts.ToIso).ToList()));

    private static BookableContent FromJson(string json)
    {
        var stored = JsonSerializer.Deserialize<Stored>(json) ?? throw new InvalidOperationException("Empty bookable content.");
        LanguageCodeExtensions.TryParseIsoCode(stored.Source, out var source);
        return Read.Value(
            BookableContent.Create(
                source,
                Texts.FromIso(stored.Name),
                stored.Description is null ? null : Texts.FromIso(stored.Description),
                (stored.Highlights ?? []).Select(Texts.FromIso).ToList()),
            json);
    }

    private sealed record Stored(string Source, Dictionary<string, string> Name, Dictionary<string, string>? Description, List<Dictionary<string, string>>? Highlights);
}

/// <summary>
/// The details as jsonb: the kind's JSON (with its "v") plus "kind", so a row can be read on its own. Reading goes
/// through <see cref="DetailsJson.Read"/>: older versions are upgraded, invalid rows fail loudly.
/// </summary>
internal sealed class BookableDetailsConverter() : ValueConverter<BookableDetails, string>(d => ToJson(d), json => FromJson(json))
{
    public const string KindProperty = "kind";

    private static string ToJson(BookableDetails details)
    {
        var node = JsonNode.Parse(DetailsJson.Write(details))!.AsObject();
        node[KindProperty] = details.Kind.ToString();
        return node.ToJsonString();
    }

    private static BookableDetails FromJson(string json)
    {
        var node = JsonNode.Parse(json)?.AsObject() ?? throw new InvalidOperationException("Empty bookable details.");
        var kindText = node[KindProperty]?.GetValue<string>();
        if (!Enum.TryParse<BookableKind>(kindText, out var kind))
        {
            throw new InvalidOperationException($"Stored bookable details have no valid kind: {kindText}");
        }

        node.Remove(KindProperty);
        return Read.Value(DetailsJson.Read(kind, node.ToJsonString()), json);
    }
}

/// <summary>Details are compared by their stored JSON (lists inside are not value-equal by themselves).</summary>
internal sealed class BookableDetailsComparer() : ValueComparer<BookableDetails>(
    (a, b) => (a == null && b == null) || (a != null && b != null && DetailsJson.Write(a) == DetailsJson.Write(b)),
    d => DetailsJson.Write(d).GetHashCode(StringComparison.Ordinal),
    d => d);

/// <summary>The photos as a jsonb array (small, always read with the item).</summary>
internal sealed class MediaListConverter() : ValueConverter<List<MediaItem>, string>(list => ToJson(list), json => FromJson(json))
{
    public static readonly ValueComparer<List<MediaItem>> Comparer = new(
        (a, b) => (a ?? new List<MediaItem>()).SequenceEqual(b ?? new List<MediaItem>()),
        list => list.Aggregate(0, (hash, item) => HashCode.Combine(hash, item.GetHashCode())),
        list => list.ToList());

    private static string ToJson(List<MediaItem> list) =>
        JsonSerializer.Serialize(list.Select(m => new Stored(m.FileKey, m.Kind.ToString(), m.SortOrder)).ToList());

    private static List<MediaItem> FromJson(string json) =>
        (JsonSerializer.Deserialize<List<Stored>>(json) ?? [])
            .Select(s => Read.Value(MediaItem.Create(s.Key, Enum.Parse<MediaKind>(s.Kind), s.Order), s.Key))
            .ToList();

    private sealed record Stored(string Key, string Kind, int Order);
}

/// <summary>The options copied at booking time (never change afterwards).</summary>
internal sealed class BookedOptionsConverter() : ValueConverter<List<BookedOption>, string>(list => ToJson(list), json => FromJson(json))
{
    public static readonly ValueComparer<List<BookedOption>> Comparer = new(
        (a, b) => (a ?? new List<BookedOption>()).SequenceEqual(b ?? new List<BookedOption>()),
        list => list.Count,
        list => list.ToList());

    private static string ToJson(List<BookedOption> list) =>
        JsonSerializer.Serialize(list.Select(o => new Stored(o.Code, Texts.ToIso(o.Name), o.Price.Amount, o.Price.Currency.Code)).ToList());

    private static List<BookedOption> FromJson(string json) =>
        (JsonSerializer.Deserialize<List<Stored>>(json) ?? [])
            .Select(s => new BookedOption(
                s.Code,
                Texts.FromIso(s.Name),
                Read.Value(Money.Create(s.Amount, Read.Value(Currency.FromCode(s.Currency), s.Currency)), s.Code)))
            .ToList();

    private sealed record Stored(string Code, Dictionary<string, string> Name, decimal Amount, string Currency);
}

/// <summary>The status history as a jsonb array (append-only, read with the request).</summary>
internal sealed class StatusLogConverter() : ValueConverter<List<BookingStatusChange>, string>(list => ToJson(list), json => FromJson(json))
{
    public static readonly ValueComparer<List<BookingStatusChange>> Comparer = new(
        (a, b) => (a ?? new List<BookingStatusChange>()).SequenceEqual(b ?? new List<BookingStatusChange>()),
        list => list.Count,
        list => list.ToList());

    private static string ToJson(List<BookingStatusChange> list) =>
        JsonSerializer.Serialize(list.Select(c => new Stored(c.From?.ToString(), c.To.ToString(), c.Note, c.ActorId, c.AtUtc)).ToList());

    private static List<BookingStatusChange> FromJson(string json) =>
        (JsonSerializer.Deserialize<List<Stored>>(json) ?? [])
            .Select(s => new BookingStatusChange(
                s.From is null ? null : Enum.Parse<BookingStatus>(s.From),
                Enum.Parse<BookingStatus>(s.To),
                s.Note,
                s.ActorId,
                s.AtUtc))
            .ToList();

    private sealed record Stored(string? From, string To, string? Note, Guid? ActorId, DateTimeOffset AtUtc);
}

internal static class Texts
{
    public static Dictionary<string, string> ToIso(LocalizedText text) => text.Values.ToDictionary(p => p.Key.ToIsoCode(), p => p.Value);

    public static LocalizedText FromIso(Dictionary<string, string> values)
    {
        var map = new Dictionary<LanguageCode, string>();
        foreach (var (iso, value) in values)
        {
            if (LanguageCodeExtensions.TryParseIsoCode(iso, out var language))
            {
                map[language] = value;
            }
        }

        return Read.Value(LocalizedText.Create(map), string.Join(',', values.Keys));
    }
}

internal static class Read
{
    public static T Value<T>(Result<T> result, string stored) =>
        result.IsSuccess
            ? result.Value
            : throw new InvalidOperationException($"Stored value '{stored}' is not a valid {typeof(T).Name}: {result.Error.Code}");
}
