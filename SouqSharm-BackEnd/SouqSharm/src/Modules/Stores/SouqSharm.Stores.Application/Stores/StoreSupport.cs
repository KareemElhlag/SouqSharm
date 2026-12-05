using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;
using SouqSharm.Stores.Contracts;
using SouqSharm.Stores.Domain.Errors;
using SouqSharm.Stores.Domain.Stores;

namespace SouqSharm.Stores.Application.Stores;

/// <summary>Builds store texts from request values (iso codes → <see cref="LocalizedText"/>).</summary>
internal static class StoreTexts
{
    public static Result<StoreProfile> Profile(string? sourceLanguage, string? name, string? description)
    {
        if (!LanguageCodeExtensions.TryParseIsoCode(sourceLanguage, out var language))
        {
            return StoreErrors.LanguageUnsupported.ForField("sourceLanguage");
        }

        var names = LocalizedText.Create(language, name ?? string.Empty);
        if (names.IsFailure)
        {
            return names.Error.ForField("name");
        }

        LocalizedText? descriptions = null;
        if (!string.IsNullOrWhiteSpace(description))
        {
            var created = LocalizedText.Create(language, description);
            if (created.IsFailure)
            {
                return created.Error.ForField("description");
            }

            descriptions = created.Value;
        }

        return StoreProfile.Create(language, names.Value, descriptions);
    }

    public static Result<StoreProfile> Translations(
        LanguageCode sourceLanguage,
        IReadOnlyDictionary<string, string>? names,
        IReadOnlyDictionary<string, string>? descriptions)
    {
        var name = Localized(names, "names");
        if (name.IsFailure)
        {
            return name.Error;
        }

        LocalizedText? description = null;
        if (descriptions is { Count: > 0 })
        {
            var created = Localized(descriptions, "descriptions");
            if (created.IsFailure)
            {
                return created.Error;
            }

            description = created.Value;
        }

        return StoreProfile.Create(sourceLanguage, name.Value, description);
    }

    /// <summary>iso code → text. Unknown codes are refused.</summary>
    public static Result<LocalizedText> Localized(IReadOnlyDictionary<string, string>? values, string field)
    {
        var map = new Dictionary<LanguageCode, string>();
        foreach (var (iso, text) in values ?? new Dictionary<string, string>())
        {
            if (!LanguageCodeExtensions.TryParseIsoCode(iso, out var language))
            {
                return StoreErrors.LanguageUnsupported.ForField(field);
            }

            map[language] = text;
        }

        var created = LocalizedText.Create(map);
        return created.IsFailure ? created.Error.ForField(field) : created;
    }

    public static IReadOnlyDictionary<string, string>? ToIso(LocalizedText? text) =>
        text?.Values.ToDictionary(pair => pair.Key.ToIsoCode(), pair => pair.Value);
}

internal static class StoreViews
{
    public static StoreDetailsResponse Details(Store store) => new(
        store.Id.Value,
        store.Number.Value,
        store.CategoryId.Value,
        store.Status.ToString(),
        (int)store.Capabilities,
        store.Currency.Code,
        store.Allows360Media,
        store.Owner?.UserId,
        StoreTexts.ToIso(store.Profile?.Name),
        StoreTexts.ToIso(store.Profile?.Description),
        store.PendingProfileEdit?.Id,
        store.StatusHistory
            .Select(c => new StoreStatusEntry(c.From.ToString(), c.To.ToString(), c.Reason, c.ActorId, c.AtUtc))
            .ToList());

    public static StoreInfo Info(Store store) => new(
        store.Id.Value,
        store.Number.Value,
        store.Profile?.Name,
        (StoreState)(int)store.Status,
        store.CanPublish(StoreCapabilities.Products),
        store.Currency.Code,
        store.Allows360Media,
        store.Owner?.UserId);
}
