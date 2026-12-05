using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedServices.Storage.Application.Domain;

namespace SouqSharm.SharedServices.Storage.Application.Abstractions;

/// <summary>The storage service's unit of work (schema storage).</summary>
public interface IStorageUnitOfWork : IUnitOfWork;

public interface IStoredObjectRepository
{
    Task<StoredObject?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<StoredObject?> GetByKeyAsync(string key, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<StoredObject>> ListByKeysAsync(IReadOnlyCollection<string> keys, CancellationToken cancellationToken = default);

    /// <summary>The owner's uploads that no module uses yet, newest first.</summary>
    Task<IReadOnlyList<StoredObject>> ListUnclaimedAsync(Guid ownerUserId, CancellationToken cancellationToken = default);

    void Add(StoredObject storedObject);
}

/// <summary>Signs read links so the content endpoint can serve a key without a sign-in, until the link expires.</summary>
public interface IObjectLinkSigner
{
    string Sign(string key, long expiresAtUnixSeconds);

    bool IsValid(string key, long expiresAtUnixSeconds, string? signature, DateTimeOffset now);
}
