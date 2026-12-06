using SouqSharm.SharedKernel.Results;

namespace SouqSharm.SharedKernel.Primitives;

/// <summary>
/// Helpers for translatable content (merchant writes one language, the team completes the others at approval), shared
/// by products (Listings) and bookables (Bookables): reading iso-code maps from requests, writing them back, and
/// finding the first language still missing before approval.
/// </summary>
public static class Translations
{
    /// <summary>
    /// iso code → text. A code the platform does not offer answers <paramref name="unsupported"/> (each module passes its
    /// own error) with <paramref name="field"/> set.
    /// </summary>
    public static Result<LocalizedText> FromIso(
        IReadOnlyDictionary<string, string>? values,
        ISupportedLanguages languages,
        Error unsupported,
        string field)
    {
        ArgumentNullException.ThrowIfNull(languages);
        ArgumentNullException.ThrowIfNull(unsupported);

        var map = new Dictionary<LanguageCode, string>();
        foreach (var (iso, text) in values ?? new Dictionary<string, string>())
        {
            if (!LanguageCode.TryParse(iso, out var language) || !languages.IsSupported(language))
            {
                return unsupported.ForField(field);
            }

            map[language] = text;
        }

        var created = LocalizedText.Create(map);
        return created.IsFailure ? created.Error.ForField(field) : created;
    }

    /// <summary>iso code → text, for responses (null stays null).</summary>
    public static IReadOnlyDictionary<string, string>? ToIso(LocalizedText? text) =>
        text?.Values.ToDictionary(pair => pair.Key.ToIsoCode(), pair => pair.Value);

    /// <summary>The first of <paramref name="required"/> missing in any of <paramref name="texts"/> (nulls are skipped).</summary>
    public static LanguageCode? FirstMissing(IEnumerable<LanguageCode> required, IEnumerable<LocalizedText?> texts)
    {
        ArgumentNullException.ThrowIfNull(required);
        ArgumentNullException.ThrowIfNull(texts);

        var present = texts.OfType<LocalizedText>().ToList();
        return required
            .Where(language => present.Any(text => !text.Has(language)))
            .Select(language => (LanguageCode?)language)
            .FirstOrDefault();
    }
}
