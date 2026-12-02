using System.Text.Json;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;
using SouqSharm.Stores.Domain.Categories;
using SouqSharm.Stores.Domain.Stores;

namespace SouqSharm.Stores.Infrastructure.Persistence;

// Reading back re-runs the domain validation: a stored value that no longer passes it fails loudly.

internal sealed class StoreIdConverter() : ValueConverter<StoreId, Guid>(id => id.Value, value => new StoreId(value));

internal sealed class StoreCategoryIdConverter() : ValueConverter<StoreCategoryId, Guid>(id => id.Value, value => new StoreCategoryId(value));

internal sealed class StoreNumberConverter() : ValueConverter<StoreNumber, string>(n => n.Value, value => Read.Value(StoreNumber.Create(value), value));

/// <summary>{"source":"ar","name":{"ar":"…"},"description":{…}} in a jsonb column.</summary>
internal sealed class StoreProfileConverter() : ValueConverter<StoreProfile, string>(p => ToJson(p), json => FromJson(json))
{
    private static string ToJson(StoreProfile profile) => JsonSerializer.Serialize(new Stored(
        profile.SourceLanguage.ToIsoCode(),
        Texts.ToIso(profile.Name),
        profile.Description is null ? null : Texts.ToIso(profile.Description)));

    private static StoreProfile FromJson(string json)
    {
        var stored = JsonSerializer.Deserialize<Stored>(json) ?? throw new InvalidOperationException("Empty store profile.");
        LanguageCodeExtensions.TryParseIsoCode(stored.Source, out var source);
        return Read.Value(
            StoreProfile.Create(source, Texts.FromIso(stored.Name), stored.Description is null ? null : Texts.FromIso(stored.Description)),
            json);
    }

    private sealed record Stored(string Source, Dictionary<string, string> Name, Dictionary<string, string>? Description);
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
