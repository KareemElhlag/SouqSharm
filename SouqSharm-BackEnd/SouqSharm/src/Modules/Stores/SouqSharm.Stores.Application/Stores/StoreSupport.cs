using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;
using SouqSharm.Stores.Contracts;
using SouqSharm.Stores.Domain.Errors;
using SouqSharm.Stores.Domain.Stores;

namespace SouqSharm.Stores.Application.Stores;

/// <summary>Builds store texts from request values (iso codes → <see cref="LocalizedText"/>).</summary>
internal static class StoreTexts
{
    public static Result<StoreProfile> Profile(string? sourceLanguage, string? name, string? description, ISupportedLanguages languages)
    {
        if (!LanguageCode.TryParse(sourceLanguage, out var language) || !languages.IsSupported(language))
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
        IReadOnlyDictionary<string, string>? descriptions,
        ISupportedLanguages languages)
    {
        var name = Localized(names, "names", languages);
        if (name.IsFailure)
        {
            return name.Error;
        }

        LocalizedText? description = null;
        if (descriptions is { Count: > 0 })
        {
            var created = Localized(descriptions, "descriptions", languages);
            if (created.IsFailure)
            {
                return created.Error;
            }

            description = created.Value;
        }

        return StoreProfile.Create(sourceLanguage, name.Value, description);
    }

    /// <summary>iso code → text. Languages the platform does not offer (settings) are refused.</summary>
    public static Result<LocalizedText> Localized(IReadOnlyDictionary<string, string>? values, string field, ISupportedLanguages languages)
    {
        var map = new Dictionary<LanguageCode, string>();
        foreach (var (iso, text) in values ?? new Dictionary<string, string>())
        {
            if (!LanguageCode.TryParse(iso, out var language) || !languages.IsSupported(language))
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
    public static StoreDetailsResponse Details(Store store, IReadOnlyDictionary<string, string>? urls = null) => new(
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
            .ToList(),
        store.Media
            .OrderBy(m => m.Role)
            .ThenBy(m => m.Item.SortOrder)
            .Select(m => new StoreMediaEntry(
                m.Id,
                m.Item.FileKey,
                m.Item.Kind == MediaKind.Panorama360 ? "panorama360" : "image",
                m.Role.ToString().ToLowerInvariant(),
                m.Item.SortOrder,
                m.Approval.State.ToString(),
                m.Approval.State == ApprovalState.Rejected ? m.Approval.LastReview?.Reason : null,
                urls?.GetValueOrDefault(m.Item.FileKey)))
            .ToList(),
        store.Location is { } l ? new StoreLocationView(l.Latitude, l.Longitude, l.Address) : null,
        store.AddressPublished,
        store.DirectContact is { } c ? new StoreContactView(c.Phone, c.Address) : null);

    public static StoreInfo Info(Store store) => new(
        store.Id.Value,
        store.Number.Value,
        store.Profile?.Name,
        (StoreState)(int)store.Status,
        store.CanPublish(StoreCapabilities.Products),
        store.Currency.Code,
        store.Allows360Media,
        store.Owner?.UserId,
        (PublishCapabilities)(int)store.Capabilities);
}
