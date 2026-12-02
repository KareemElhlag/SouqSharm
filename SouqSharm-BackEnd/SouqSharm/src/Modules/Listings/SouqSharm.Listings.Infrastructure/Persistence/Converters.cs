using System.Text.Json;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using SouqSharm.Listings.Domain.Offers;
using SouqSharm.Listings.Domain.Products;
using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Listings.Infrastructure.Persistence;

// Reading back re-runs the domain validation: a stored value that no longer passes it fails loudly.

internal sealed class ProductIdConverter() : ValueConverter<ProductId, Guid>(id => id.Value, value => new ProductId(value));

internal sealed class ProductCategoryIdConverter() : ValueConverter<ProductCategoryId, Guid>(id => id.Value, value => new ProductCategoryId(value));

internal sealed class ProductOfferIdConverter() : ValueConverter<ProductOfferId, Guid>(id => id.Value, value => new ProductOfferId(value));

internal sealed class BarcodeConverter() : ValueConverter<Barcode, string>(b => b.Value, value => Read.Value(Barcode.Create(value), value));

internal sealed class SkuConverter() : ValueConverter<Sku, string>(s => s.Value, value => Read.Value(Sku.Create(value), value));

/// <summary>{"source":"ar","name":{…},"description":{…},"features":[{…}]} in a jsonb column.</summary>
internal sealed class ProductContentConverter() : ValueConverter<ProductContent, string>(c => ToJson(c), json => FromJson(json))
{
    private static string ToJson(ProductContent content) => JsonSerializer.Serialize(new Stored(
        content.SourceLanguage.ToIsoCode(),
        Texts.ToIso(content.Name),
        content.Description is null ? null : Texts.ToIso(content.Description),
        content.Features.Select(Texts.ToIso).ToList()));

    private static ProductContent FromJson(string json)
    {
        var stored = JsonSerializer.Deserialize<Stored>(json) ?? throw new InvalidOperationException("Empty product content.");
        LanguageCodeExtensions.TryParseIsoCode(stored.Source, out var source);
        return Read.Value(
            ProductContent.Create(
                source,
                Texts.FromIso(stored.Name),
                stored.Description is null ? null : Texts.FromIso(stored.Description),
                (stored.Features ?? []).Select(Texts.FromIso).ToList()),
            json);
    }

    private sealed record Stored(string Source, Dictionary<string, string> Name, Dictionary<string, string>? Description, List<Dictionary<string, string>>? Features);
}

/// <summary>The product photos as a jsonb array (small, always read with the product).</summary>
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
