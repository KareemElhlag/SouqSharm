using System.Text.Json;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using SouqSharm.SharedKernel.Primitives;

namespace SouqSharm.SharedKernel.Infrastructure.Persistence.Converters;

/// <summary>
/// Stores <see cref="LocalizedText"/> as JSON keyed by ISO code — {"en":"...","ar":"..."} — in a jsonb column.
/// Use with <c>.HasConversion&lt;LocalizedTextConverter&gt;().HasColumnType("jsonb")</c>.
/// </summary>
public sealed class LocalizedTextConverter() : ValueConverter<LocalizedText, string>(
    text => ToJson(text),
    json => FromJson(json))
{
    private static string ToJson(LocalizedText text) =>
        JsonSerializer.Serialize(text.Values.ToDictionary(pair => pair.Key.ToIsoCode(), pair => pair.Value));

    private static LocalizedText FromJson(string json)
    {
        var raw = JsonSerializer.Deserialize<Dictionary<string, string>>(json) ?? [];
        var values = new Dictionary<LanguageCode, string>();
        foreach (var (iso, value) in raw)
        {
            // Unknown languages in old rows are skipped instead of failing the whole read.
            if (LanguageCodeExtensions.TryParseIsoCode(iso, out var language))
            {
                values[language] = value;
            }
        }

        var result = LocalizedText.Create(values);
        return result.IsSuccess
            ? result.Value
            : throw new InvalidOperationException($"Stored localized text is invalid: {json}");
    }
}
