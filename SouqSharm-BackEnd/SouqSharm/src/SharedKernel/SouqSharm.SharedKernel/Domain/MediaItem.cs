using SouqSharm.SharedKernel.Errors;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.SharedKernel.Domain;

/// <summary>Plain photo, or a 360° panorama (shown as a normal image until a viewer exists: decision 6).</summary>
public enum MediaKind
{
    Image = 1,
    Panorama360 = 2,
}

/// <summary>
/// A stored file attached to a store or a listing: the storage key (from IObjectStorage, claimed through IStoredObjects), its kind and its position.
/// The owner decides whether <see cref="MediaKind.Panorama360"/> is allowed (store flag Allows360Media).
/// </summary>
public sealed class MediaItem : ValueObject
{
    public const int MaxKeyLength = 300;

    private MediaItem(string fileKey, MediaKind kind, int sortOrder)
    {
        FileKey = fileKey;
        Kind = kind;
        SortOrder = sortOrder;
    }

    public string FileKey { get; }

    public MediaKind Kind { get; }

    public int SortOrder { get; }

    public static Result<MediaItem> Create(string? fileKey, MediaKind kind, int sortOrder)
    {
        var key = fileKey?.Trim() ?? string.Empty;
        if (key.Length == 0 || key.Length > MaxKeyLength || key.Any(char.IsWhiteSpace) || !Enum.IsDefined(kind) || sortOrder < 0)
        {
            return MediaErrors.KeyInvalid;
        }

        return new MediaItem(key, kind, sortOrder);
    }

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return FileKey;
        yield return Kind;
        yield return SortOrder;
    }
}

public static class MediaErrors
{
    public static readonly Error KeyInvalid = new(SharedKernelErrorCodes.Media.KeyInvalid, ("max", MediaItem.MaxKeyLength.ToString(System.Globalization.CultureInfo.InvariantCulture)));
}
