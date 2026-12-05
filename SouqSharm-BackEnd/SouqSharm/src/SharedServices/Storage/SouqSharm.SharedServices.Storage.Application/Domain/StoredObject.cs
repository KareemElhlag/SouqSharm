using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Results;
using SouqSharm.SharedServices.Storage.Application.Errors;

namespace SouqSharm.SharedServices.Storage.Application.Domain;

public enum StoredObjectState
{
    /// <summary>Uploaded by its owner, not used yet. Deleted by the clean-up if nobody claims it in time.</summary>
    Uploaded = 1,

    /// <summary>Claimed by a module for its purpose (a store photo, a product photo…).</summary>
    Attached = 2,

    /// <summary>No longer used; the clean-up deletes the bytes and the row.</summary>
    Released = 3,
}

/// <summary>
/// One object in the storage: who uploaded it, why, what it really is (type found from its bytes, size, SHA-256) and
/// whether a module uses it. The key is generated here, never taken from the client.
/// </summary>
public sealed class StoredObject : AggregateRoot<Guid>
{
    public const int MaxFileNameLength = 200;

    private StoredObject(Guid id, string key, string purpose, Guid ownerUserId, string fileName, string contentType, long sizeInBytes, string sha256, DateTimeOffset now)
        : base(id)
    {
        Key = key;
        Purpose = purpose;
        OwnerUserId = ownerUserId;
        FileName = fileName;
        ContentType = contentType;
        SizeInBytes = sizeInBytes;
        Sha256 = sha256;
        State = StoredObjectState.Uploaded;
        CreatedAtUtc = now;
    }

    /// <summary>Required by EF Core.</summary>
    private StoredObject()
    {
        Key = null!;
        Purpose = null!;
        FileName = null!;
        ContentType = null!;
        Sha256 = null!;
    }

    public string Key { get; private set; }

    public string Purpose { get; private set; }

    public Guid OwnerUserId { get; private set; }

    /// <summary>The client's file name, cleaned (display only; never used to build the key).</summary>
    public string FileName { get; private set; }

    public string ContentType { get; private set; }

    public long SizeInBytes { get; private set; }

    public string Sha256 { get; private set; }

    public StoredObjectState State { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public DateTimeOffset? AttachedAtUtc { get; private set; }

    public DateTimeOffset? ReleasedAtUtc { get; private set; }

    public static StoredObject Upload(string purpose, Guid ownerUserId, string? fileName, ImageType type, long sizeInBytes, string sha256, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(purpose);
        ArgumentNullException.ThrowIfNull(type);
        ArgumentException.ThrowIfNullOrWhiteSpace(sha256);
        var id = Guid.CreateVersion7(now);
        var key = ObjectKeys.Create(purpose, id, type.Extension, now);
        return new StoredObject(id, key, purpose, ownerUserId, CleanFileName(fileName, type.Extension), type.ContentType, sizeInBytes, sha256, now);
    }

    /// <summary>Claims the object for <paramref name="purpose"/>. Claiming again by the same owner for the same purpose is fine.</summary>
    public Result Attach(Guid ownerUserId, string purpose, DateTimeOffset now)
    {
        if (State == StoredObjectState.Released)
        {
            return StorageErrors.NotFound;
        }

        if (ownerUserId != OwnerUserId)
        {
            return StorageErrors.NotOwner;
        }

        if (!string.Equals(purpose, Purpose, StringComparison.Ordinal))
        {
            return StorageErrors.PurposeMismatch;
        }

        if (State == StoredObjectState.Uploaded)
        {
            State = StoredObjectState.Attached;
            AttachedAtUtc = now;
        }

        return Result.Success();
    }

    /// <summary>Not used any more: the clean-up deletes it.</summary>
    public void Release(DateTimeOffset now)
    {
        if (State != StoredObjectState.Released)
        {
            State = StoredObjectState.Released;
            ReleasedAtUtc = now;
        }
    }

    /// <summary>The owner deletes an upload nobody uses yet.</summary>
    public Result DeleteByOwner(Guid ownerUserId, DateTimeOffset now)
    {
        if (ownerUserId != OwnerUserId || State == StoredObjectState.Released)
        {
            return StorageErrors.NotFound;
        }

        if (State == StoredObjectState.Attached)
        {
            return StorageErrors.InUse;
        }

        Release(now);
        return Result.Success();
    }

    private static string CleanFileName(string? fileName, string extension)
    {
        var name = Path.GetFileName(fileName ?? string.Empty);
        name = new string(name.Where(c => !char.IsControl(c) && c is not ('/' or '\\' or '"' or '<' or '>')).ToArray()).Trim();
        if (name.Length == 0)
        {
            name = "file" + extension;
        }

        return name.Length > MaxFileNameLength ? name[..MaxFileNameLength] : name;
    }
}
