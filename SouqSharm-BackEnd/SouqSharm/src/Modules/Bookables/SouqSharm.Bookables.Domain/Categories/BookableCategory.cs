using SouqSharm.Bookables.Domain.Catalog;
using SouqSharm.Bookables.Domain.Errors;
using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Bookables.Domain.Categories;

/// <summary>
/// Category of activities, courses or services (one tree per kind, separate from product categories), managed by the
/// team. One level of parents; a category can be turned off without touching its items.
/// </summary>
public sealed class BookableCategory : AggregateRoot<BookableCategoryId>
{
    public const int MinSlugLength = 2;
    public const int MaxSlugLength = 50;

    private BookableCategory(BookableCategoryId id, BookableKind kind, string slug, LocalizedText name, BookableCategoryId? parentId)
        : base(id)
    {
        Kind = kind;
        Slug = slug;
        Name = name;
        ParentId = parentId;
        IsActive = true;
    }

    /// <summary>Required by EF Core.</summary>
    private BookableCategory()
    {
        Slug = string.Empty;
        Name = null!;
    }

    public BookableKind Kind { get; private set; }

    public string Slug { get; private set; }

    public LocalizedText Name { get; private set; }

    public BookableCategoryId? ParentId { get; private set; }

    public bool IsActive { get; private set; }

    /// <summary>The id is time-ordered from <paramref name="now"/> (IClock), like items and bookings.</summary>
    public static Result<BookableCategory> Create(BookableKind kind, string? slug, LocalizedText name, BookableCategory? parent, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(name);

        if (!Enum.IsDefined(kind))
        {
            return BookableErrors.KindInvalid;
        }

        var normalized = slug?.Trim().ToLowerInvariant() ?? string.Empty;
        if (normalized.Length is < MinSlugLength or > MaxSlugLength || !Slugs.IsValid(normalized))
        {
            return BookableErrors.CategorySlugInvalid;
        }

        if (parent is not null && parent.Kind != kind)
        {
            return BookableErrors.CategoryKindMismatch;
        }

        if (parent is { IsActive: false })
        {
            return BookableErrors.CategoryInactive;
        }

        return new BookableCategory(new BookableCategoryId(Guid.CreateVersion7(now)), kind, normalized, name, parent?.Id);
    }

    public void Rename(LocalizedText name)
    {
        ArgumentNullException.ThrowIfNull(name);
        Name = name;
    }

    /// <summary>An inactive category takes no new items; existing ones stay where they are.</summary>
    public void SetActive(bool active) => IsActive = active;
}
