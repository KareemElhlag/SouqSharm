using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Errors;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.SharedKernel.Primitives;

/// <summary>
/// Text stored in one or more platform languages (names, descriptions, categories).
/// At least one language is required; missing languages fall back on read.
/// </summary>
public sealed class LocalizedText : ValueObject
{
    private readonly Dictionary<LanguageCode, string> _values;

    private LocalizedText(Dictionary<LanguageCode, string> values)
    {
        _values = values;
    }

    public IReadOnlyDictionary<LanguageCode, string> Values => _values;

    public static Result<LocalizedText> Create(IReadOnlyDictionary<LanguageCode, string> values)
    {
        ArgumentNullException.ThrowIfNull(values);

        var cleaned = values
            .Where(pair => !string.IsNullOrWhiteSpace(pair.Value))
            .ToDictionary(pair => pair.Key, pair => pair.Value.Trim());

        if (cleaned.Count == 0)
        {
            return LocalizedTextErrors.Empty;
        }

        if (cleaned.Keys.Any(language => !Enum.IsDefined(language)))
        {
            return LocalizedTextErrors.UnsupportedLanguage;
        }

        if (cleaned.Values.Any(TextRules.HasUnsafeCharacters))
        {
            return LocalizedTextErrors.InvalidCharacters;
        }

        return new LocalizedText(cleaned);
    }

    public static Result<LocalizedText> Create(LanguageCode language, string text) =>
        Create(new Dictionary<LanguageCode, string> { [language] = text });

    public bool Has(LanguageCode language) => _values.ContainsKey(language);

    /// <summary>Returns the requested language, then the fallback, then any available language.</summary>
    public string Get(LanguageCode language, LanguageCode fallback = LanguageCode.English)
    {
        if (_values.TryGetValue(language, out var text))
        {
            return text;
        }

        if (_values.TryGetValue(fallback, out text))
        {
            return text;
        }

        return _values.Values.First();
    }

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        foreach (var pair in _values.OrderBy(p => p.Key))
        {
            yield return pair.Key;
            yield return pair.Value;
        }
    }
}

public static class LocalizedTextErrors
{
    public static readonly Error Empty = new(SharedKernelErrorCodes.LocalizedText.Empty);

    public static readonly Error UnsupportedLanguage = new(SharedKernelErrorCodes.LocalizedText.UnsupportedLanguage);
    public static readonly Error InvalidCharacters = new(SharedKernelErrorCodes.LocalizedText.InvalidCharacters);
}
