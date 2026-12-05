using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;
using SouqSharm.Stores.Domain.Errors;

namespace SouqSharm.Stores.Domain.Stores;

/// <summary>
/// Name and description of a store. Written in one language (<see cref="SourceLanguage"/>, the merchant's); the team
/// adds the other languages when it approves (decision 4). Stored later as one row per language.
/// </summary>
public sealed class StoreProfile : ValueObject
{
    public const int MaxNameLength = 150;
    public const int MaxDescriptionLength = 2000;

    private StoreProfile(LanguageCode sourceLanguage, LocalizedText name, LocalizedText? description)
    {
        SourceLanguage = sourceLanguage;
        Name = name;
        Description = description;
    }

    public LanguageCode SourceLanguage { get; }

    public LocalizedText Name { get; }

    public LocalizedText? Description { get; }

    public static Result<StoreProfile> Create(LanguageCode sourceLanguage, LocalizedText name, LocalizedText? description)
    {
        ArgumentNullException.ThrowIfNull(name);

        if (!name.Has(sourceLanguage) || (description is not null && !description.Has(sourceLanguage)))
        {
            return StoreErrors.SourceLanguageMissing;
        }

        if (name.Values.Values.Any(v => string.IsNullOrWhiteSpace(v) || v.Length > MaxNameLength))
        {
            return StoreErrors.NameInvalid(MaxNameLength);
        }

        if (description is not null && description.Values.Values.Any(v => v.Length > MaxDescriptionLength))
        {
            return StoreErrors.DescriptionTooLong(MaxDescriptionLength);
        }

        return new StoreProfile(sourceLanguage, name, description);
    }

    /// <summary>The first of <paramref name="required"/> missing from the name or the description (approval needs them all).</summary>
    public LanguageCode? FirstMissingLanguage(IEnumerable<LanguageCode> required) =>
        (required ?? throw new ArgumentNullException(nameof(required)))
            .Where(language => !Name.Has(language) || (Description is not null && !Description.Has(language)))
            .Select(language => (LanguageCode?)language)
            .FirstOrDefault();

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return SourceLanguage;
        yield return Name;
        yield return Description;
    }
}

/// <summary>Phone and address shown on the store page. Only for categories like police or hospitals (decision 5).</summary>
public sealed class DirectContact : ValueObject
{
    public const int MaxAddressLength = 300;

    private DirectContact(string phone, string address)
    {
        Phone = phone;
        Address = address;
    }

    public string Phone { get; }

    public string Address { get; }

    public static Result<DirectContact> Create(string? phone, string? address)
    {
        var digits = phone?.Trim() ?? string.Empty;
        var place = address?.Trim() ?? string.Empty;
        var phoneOk = digits.Length is >= 3 and <= 20
            && digits.Select((c, i) => char.IsAsciiDigit(c) || (c == '+' && i == 0)).All(ok => ok);

        if (!phoneOk || place.Length == 0 || place.Length > MaxAddressLength)
        {
            return StoreErrors.ContactInvalid(MaxAddressLength);
        }

        return new DirectContact(digits, place);
    }

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return Phone;
        yield return Address;
    }
}

/// <summary>Where the store is (map pin + optional written address).</summary>
public sealed class StoreLocation : ValueObject
{
    public const int MaxAddressLength = 300;

    private StoreLocation(double latitude, double longitude, string? address)
    {
        Latitude = latitude;
        Longitude = longitude;
        Address = address;
    }

    public double Latitude { get; }

    public double Longitude { get; }

    public string? Address { get; }

    public static Result<StoreLocation> Create(double latitude, double longitude, string? address)
    {
        var place = string.IsNullOrWhiteSpace(address) ? null : address.Trim();
        if (latitude is < -90 or > 90 || longitude is < -180 or > 180 || double.IsNaN(latitude) || double.IsNaN(longitude)
            || place?.Length > MaxAddressLength)
        {
            return StoreErrors.LocationInvalid;
        }

        return new StoreLocation(latitude, longitude, place);
    }

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return Latitude;
        yield return Longitude;
        yield return Address;
    }
}
