using SouqSharm.Listings.Domain.Errors;
using SouqSharm.Listings.Domain.Products;
using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Listings.Domain.Categories;

/// <summary>
/// Product category (clothes, electronics…), managed by the team, separate from store categories (Q16).
/// One level of parents is enough for v1; a category can be switched off without touching its products.
/// </summary>
public sealed class ProductCategory : AggregateRoot<ProductCategoryId>
{
    public const int MinSlugLength = 2;
    public const int MaxSlugLength = 50;

    private ProductCategory(ProductCategoryId id, string slug, LocalizedText name, ProductCategoryId? parentId)
        : base(id)
    {
        Slug = slug;
        Name = name;
        ParentId = parentId;
        IsActive = true;
    }

    /// <summary>Required by EF Core.</summary>
    private ProductCategory()
    {
        Slug = string.Empty;
        Name = null!;
    }

    public string Slug { get; private set; }

    public LocalizedText Name { get; private set; }

    public ProductCategoryId? ParentId { get; private set; }

    public bool IsActive { get; private set; }

    /// <summary>The id is time-ordered from <paramref name="now"/> (IClock), like products.</summary>
    public static Result<ProductCategory> Create(string? slug, LocalizedText name, ProductCategory? parent, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(name);

        var normalized = slug?.Trim().ToLowerInvariant() ?? string.Empty;
        if (!IsValidSlug(normalized))
        {
            return ListingErrors.CategorySlugInvalid;
        }

        if (parent is { IsActive: false })
        {
            return ListingErrors.CategoryInactive;
        }

        return new ProductCategory(new ProductCategoryId(Guid.CreateVersion7(now)), normalized, name, parent?.Id);
    }

    public void Rename(LocalizedText name)
    {
        ArgumentNullException.ThrowIfNull(name);
        Name = name;
    }

    /// <summary>An inactive category takes no new products; existing ones stay where they are.</summary>
    public void SetActive(bool active) => IsActive = active;

    private static bool IsValidSlug(string slug) =>
        slug.Length is >= MinSlugLength and <= MaxSlugLength
        && slug.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == '-')
        && !slug.StartsWith('-') && !slug.EndsWith('-');
}
