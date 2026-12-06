using SouqSharm.SharedKernel.Results;

namespace SouqSharm.SharedServices.Contracts.Storage;

/// <summary>
/// What business modules use: a file is first uploaded by its owner (POST api/files), then a module claims it for one
/// purpose when it attaches the key to a store, a product… Claiming checks the owner and the purpose, so nobody can
/// attach somebody else's upload. Released files are deleted by the storage clean-up.
/// </summary>
public interface IStoredObjects
{
    /// <summary>
    /// Uploaded → Attached. Succeeds again for a key the same owner already attached for the same purpose.
    /// Fails with STG.File.NotFound, STG.File.NotOwner or STG.File.PurposeMismatch.
    /// </summary>
    Task<Result> ClaimAsync(string key, Guid ownerId, string purpose, CancellationToken cancellationToken = default);

    /// <summary>The keys are no longer used: the clean-up deletes them. Unknown keys are ignored.</summary>
    Task ReleaseAsync(IReadOnlyCollection<string> keys, CancellationToken cancellationToken = default);

    /// <summary>Read URLs (signed, short-lived) for the keys that exist; others are missing from the result.</summary>
    IReadOnlyDictionary<string, string> ReadUrls(IReadOnlyCollection<string> keys);
}

/// <summary>Why a file is uploaded. Each purpose has its allowed types (images for both now).</summary>
public static class StoragePurposes
{
    public const string StoreMedia = "store-media";
    public const string ProductMedia = "product-media";

    /// <summary>Photos of activities, courses and services (Bookables).</summary>
    public const string BookableMedia = "bookable-media";

    public static IReadOnlyList<string> All { get; } = [StoreMedia, ProductMedia, BookableMedia];

    public static bool IsKnown(string? purpose) => purpose is not null && All.Contains(purpose, StringComparer.Ordinal);
}
