using System.Security.Cryptography;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Messaging;
using SouqSharm.SharedKernel.Results;
using SouqSharm.SharedServices.Contracts.Providers;
using SouqSharm.SharedServices.Contracts.Storage;
using SouqSharm.SharedServices.Storage.Application.Abstractions;
using SouqSharm.SharedServices.Storage.Application.Domain;
using SouqSharm.SharedServices.Storage.Application.Errors;

namespace SouqSharm.SharedServices.Storage.Application.Uploads;

/// <summary>POST api/files (multipart): one image for <paramref name="Purpose"/> (see <see cref="StoragePurposes"/>).</summary>
public sealed record UploadFileCommand(Guid OwnerUserId, string? Purpose, string? FileName, Stream? Content) : ICommand<UploadedFile>;

/// <summary>GET api/files/mine: my uploads that nothing uses yet (they are deleted after Storage:UnclaimedHours).</summary>
public sealed record ListMyUploadsQuery(Guid OwnerUserId) : IQuery<IReadOnlyList<UploadedFile>>;

/// <summary>DELETE api/files/{id}: an upload of mine that nothing uses yet.</summary>
public sealed record DeleteMyUploadCommand(Guid OwnerUserId, Guid FileId) : ICommand;

/// <summary>GET api/files/content/{key}?exp&amp;sig: the bytes behind a signed read link.</summary>
public sealed record OpenObjectQuery(string Key, long ExpiresAt, string? Signature) : IQuery<ObjectContent>;

/// <param name="Key">Send this key when attaching the file to a store or a product.</param>
/// <param name="Url">Signed read link (expires).</param>
public sealed record UploadedFile(Guid Id, string Key, string Purpose, string FileName, string ContentType, long SizeInBytes, string Url, DateTimeOffset CreatedAtUtc);

public sealed record ObjectContent(Stream Content, string ContentType);

internal static class StorageLinks
{
    public static string ReadUrl(IObjectStorage storage, StorageSettings settings, string key, DateTimeOffset now) =>
        storage.GetReadUrl(key, now.AddMinutes(settings.ReadUrlMinutes)).ToString();

    public static UploadedFile View(StoredObject o, IObjectStorage storage, StorageSettings settings, DateTimeOffset now) =>
        new(o.Id, o.Key, o.Purpose, o.FileName, o.ContentType, o.SizeInBytes, ReadUrl(storage, settings, o.Key, now), o.CreatedAtUtc);
}

internal sealed class UploadFileHandler(
    IProviderRegistry<IObjectStorage> storages,
    IStoredObjectRepository objects,
    IStorageUnitOfWork unitOfWork,
    StorageSettings settings,
    IClock clock) : ICommandHandler<UploadFileCommand, UploadedFile>
{
    public async Task<Result<UploadedFile>> HandleAsync(UploadFileCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (!StoragePurposes.IsKnown(command.Purpose))
        {
            return StorageErrors.PurposeInvalid;
        }

        if (command.Content is null)
        {
            return StorageErrors.FileRequired;
        }

        // Read at most one byte past the limit: a declared length can lie.
        await using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await command.Content.ReadAsync(chunk, cancellationToken).ConfigureAwait(false)) > 0)
        {
            buffer.Write(chunk, 0, read);
            if (buffer.Length > settings.MaxUploadBytes)
            {
                return StorageErrors.TooLarge(settings.MaxUploadBytes);
            }
        }

        if (buffer.Length == 0)
        {
            return StorageErrors.FileRequired;
        }

        var bytes = buffer.GetBuffer().AsMemory(0, (int)buffer.Length);
        var type = ImageType.Detect(bytes.Span[..Math.Min(bytes.Length, ImageType.HeaderLength)]);
        if (type is null)
        {
            return StorageErrors.TypeNotAllowed(ImageType.All.Select(t => t.ContentType));
        }

        var now = clock.UtcNow;
        var sha256 = Convert.ToHexStringLower(SHA256.HashData(bytes.Span));
        var stored = StoredObject.Upload(command.Purpose!, command.OwnerUserId, command.FileName, type, buffer.Length, sha256, now);

        var storage = storages.Default;
        buffer.Position = 0;
        var put = await storage.PutAsync(new ObjectPut(stored.Key, stored.ContentType, buffer), cancellationToken).ConfigureAwait(false);
        if (put.IsFailure)
        {
            return put.Error;
        }

        objects.Add(stored);
        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            // The record is the source of truth: bytes without a record would never be cleaned up.
            await storage.DeleteAsync(stored.Key, CancellationToken.None).ConfigureAwait(false);
            throw;
        }

        return StorageLinks.View(stored, storage, settings, now);
    }
}

internal sealed class ListMyUploadsHandler(
    IProviderRegistry<IObjectStorage> storages,
    IStoredObjectRepository objects,
    StorageSettings settings,
    IClock clock) : IQueryHandler<ListMyUploadsQuery, IReadOnlyList<UploadedFile>>
{
    public async Task<Result<IReadOnlyList<UploadedFile>>> HandleAsync(ListMyUploadsQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var now = clock.UtcNow;
        var mine = await objects.ListUnclaimedAsync(query.OwnerUserId, cancellationToken).ConfigureAwait(false);
        return mine.Select(o => StorageLinks.View(o, storages.Default, settings, now)).ToList();
    }
}

internal sealed class DeleteMyUploadHandler(IStoredObjectRepository objects, IStorageUnitOfWork unitOfWork, IClock clock)
    : ICommandHandler<DeleteMyUploadCommand>
{
    public async Task<Result> HandleAsync(DeleteMyUploadCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var stored = await objects.GetByIdAsync(command.FileId, cancellationToken).ConfigureAwait(false);
        if (stored is null)
        {
            return StorageErrors.NotFound;
        }

        var deleted = stored.DeleteByOwner(command.OwnerUserId, clock.UtcNow);
        if (deleted.IsFailure)
        {
            return deleted;
        }

        // The bytes go with the next clean-up run (one place deletes objects).
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }
}

internal sealed class OpenObjectHandler(IProviderRegistry<IObjectStorage> storages, IObjectLinkSigner signer, IClock clock)
    : IQueryHandler<OpenObjectQuery, ObjectContent>
{
    public async Task<Result<ObjectContent>> HandleAsync(OpenObjectQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (!ObjectKeys.IsValid(query.Key) || !signer.IsValid(query.Key, query.ExpiresAt, query.Signature, clock.UtcNow))
        {
            return StorageErrors.LinkInvalid;
        }

        var opened = await storages.Default.OpenReadAsync(query.Key, cancellationToken).ConfigureAwait(false);
        return opened.IsFailure ? opened.Error : new ObjectContent(opened.Value, ImageType.ContentTypeOf(query.Key));
    }
}
