using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Results;
using SouqSharm.SharedServices.Contracts.Providers;
using SouqSharm.SharedServices.Contracts.Storage;
using SouqSharm.SharedServices.Storage.Application.Abstractions;
using SouqSharm.SharedServices.Storage.Application.Domain;
using SouqSharm.SharedServices.Storage.Application.Errors;

namespace SouqSharm.SharedServices.Storage.Application.Uploads;

/// <summary>
/// <see cref="IStoredObjects"/> for the business modules. Each call saves in the storage schema on its own (a separate
/// unit of work): a module claims before it saves its own change, so a failed save leaves at most an attached file
/// that nothing shows — never a shown photo whose file the clean-up deleted.
/// </summary>
public sealed class StoredObjects(
    IProviderRegistry<IObjectStorage> storages,
    IStoredObjectRepository objects,
    IStorageUnitOfWork unitOfWork,
    StorageSettings settings,
    IClock clock) : IStoredObjects
{
    public async Task<Result> ClaimAsync(string key, Guid ownerId, string purpose, CancellationToken cancellationToken = default)
    {
        if (!ObjectKeys.IsValid(key))
        {
            return StorageErrors.NotFound;
        }

        var stored = await objects.GetByKeyAsync(key, cancellationToken).ConfigureAwait(false);
        if (stored is null)
        {
            return StorageErrors.NotFound;
        }

        var attached = stored.Attach(ownerId, purpose, clock.UtcNow);
        if (attached.IsFailure)
        {
            return attached;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }

    public async Task ReleaseAsync(IReadOnlyCollection<string> keys, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(keys);
        var valid = keys.Where(ObjectKeys.IsValid).Distinct(StringComparer.Ordinal).ToList();
        if (valid.Count == 0)
        {
            return;
        }

        var now = clock.UtcNow;
        foreach (var stored in await objects.ListByKeysAsync(valid, cancellationToken).ConfigureAwait(false))
        {
            stored.Release(now);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public IReadOnlyDictionary<string, string> ReadUrls(IReadOnlyCollection<string> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        var now = clock.UtcNow;
        var storage = storages.Default;
        return keys.Where(ObjectKeys.IsValid)
            .Distinct(StringComparer.Ordinal)
            .ToDictionary(k => k, k => StorageLinks.ReadUrl(storage, settings, k, now), StringComparer.Ordinal);
    }
}
