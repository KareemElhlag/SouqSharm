using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;
using SouqSharm.Stores.Domain.Errors;
using SouqSharm.Stores.Domain.Stores;

namespace SouqSharm.Stores.Domain.Categories;

public readonly record struct StoreCategoryId(Guid Value) : IStronglyTypedId<Guid>
{
    public static StoreCategoryId New() => new(Guid.CreateVersion7());

    public override string ToString() => Value.ToString();
}

/// <summary>
/// The kind of store (restaurant, retail, hospital…), managed by the team. Gives new stores their default capabilities,
/// and decides whether a store may show a direct contact (police, hospitals: decision 5).
/// </summary>
public sealed class StoreCategory : AggregateRoot<StoreCategoryId>
{
    public const int MinSlugLength = 2;
    public const int MaxSlugLength = 50;

    private StoreCategory(StoreCategoryId id, string slug, LocalizedText name, bool allowsDirectContact, StoreCapabilities defaults)
        : base(id)
    {
        Slug = slug;
        Name = name;
        AllowsDirectContact = allowsDirectContact;
        DefaultCapabilities = defaults;
    }

    /// <summary>Required by EF Core.</summary>
    private StoreCategory()
    {
        Slug = string.Empty;
        Name = null!;
    }

    /// <summary>Stable code, e.g. "restaurant" or "hospital".</summary>
    public string Slug { get; private set; }

    public LocalizedText Name { get; private set; }

    public bool AllowsDirectContact { get; private set; }

    public StoreCapabilities DefaultCapabilities { get; private set; }

    public static Result<StoreCategory> Create(string? slug, LocalizedText name, bool allowsDirectContact, StoreCapabilities defaultCapabilities)
    {
        ArgumentNullException.ThrowIfNull(name);

        var normalized = slug?.Trim().ToLowerInvariant() ?? string.Empty;
        if (!IsValidSlug(normalized))
        {
            return StoreErrors.CategorySlugInvalid;
        }

        if (!defaultCapabilities.IsValid())
        {
            return StoreErrors.CapabilitiesInvalid;
        }

        return new StoreCategory(new StoreCategoryId(Guid.CreateVersion7()), normalized, name, allowsDirectContact, defaultCapabilities);
    }

    public void Rename(LocalizedText name)
    {
        ArgumentNullException.ThrowIfNull(name);
        Name = name;
    }

    /// <summary>Changes what new stores get; existing stores keep their own capabilities.</summary>
    public Result SetDefaultCapabilities(StoreCapabilities capabilities)
    {
        if (!capabilities.IsValid())
        {
            return StoreErrors.CapabilitiesInvalid;
        }

        DefaultCapabilities = capabilities;
        return Result.Success();
    }

    public void SetAllowsDirectContact(bool allows) => AllowsDirectContact = allows;

    private static bool IsValidSlug(string slug) =>
        slug.Length is >= MinSlugLength and <= MaxSlugLength
        && slug.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == '-')
        && !slug.StartsWith('-') && !slug.EndsWith('-');
}
