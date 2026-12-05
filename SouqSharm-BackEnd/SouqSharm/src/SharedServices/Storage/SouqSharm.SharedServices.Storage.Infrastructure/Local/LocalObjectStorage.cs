using System.Globalization;
using SouqSharm.SharedKernel.Results;
using SouqSharm.SharedServices.Contracts.Storage;
using SouqSharm.SharedServices.Storage.Application;
using SouqSharm.SharedServices.Storage.Application.Abstractions;
using SouqSharm.SharedServices.Storage.Application.Domain;
using SouqSharm.SharedServices.Storage.Application.Errors;

namespace SouqSharm.SharedServices.Storage.Infrastructure.Local;

/// <summary>
/// The "local" provider: one file per object under Storage:LocalRootPath, the key as the relative path. Only keys the
/// service generated are accepted (<see cref="ObjectKeys.IsValid"/>) and every path is checked to stay inside the
/// root. Read links point at GET api/files/content/{key} with an HMAC signature and an expiry.
/// </summary>
internal sealed class LocalObjectStorage : IObjectStorage
{
    public const string ProviderName = "local";
    public const string ContentPath = "/api/files/content/";

    private readonly string _root;
    private readonly IObjectLinkSigner _signer;

    public LocalObjectStorage(StorageSettings settings, IObjectLinkSigner signer)
    {
        ArgumentNullException.ThrowIfNull(settings);
        _signer = signer;
        var root = Path.IsPathRooted(settings.LocalRootPath)
            ? settings.LocalRootPath
            : Path.Combine(AppContext.BaseDirectory, settings.LocalRootPath);
        _root = Path.GetFullPath(root);
    }

    public string Name => ProviderName;

    public async Task<Result<StoredObjectInfo>> PutAsync(ObjectPut put, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(put);
        if (PathOf(put.Key) is not { } path)
        {
            return StorageErrors.NotFound;
        }

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var target = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true);
            await using (target.ConfigureAwait(false))
            {
                await put.Content.CopyToAsync(target, cancellationToken).ConfigureAwait(false);
            }

            return new StoredObjectInfo(put.Key, put.ContentType, new FileInfo(path).Length);
        }
        catch (IOException)
        {
            return StorageErrors.Unavailable;
        }
        catch (UnauthorizedAccessException)
        {
            return StorageErrors.Unavailable;
        }
    }

    public Task<Result<Stream>> OpenReadAsync(string key, CancellationToken cancellationToken = default)
    {
        if (PathOf(key) is not { } path || !File.Exists(path))
        {
            return Task.FromResult<Result<Stream>>(StorageErrors.NotFound);
        }

        try
        {
            Stream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);
            return Task.FromResult(Result.Success(stream));
        }
        catch (IOException)
        {
            return Task.FromResult<Result<Stream>>(StorageErrors.Unavailable);
        }
    }

    public Task<StoredObjectInfo?> HeadAsync(string key, CancellationToken cancellationToken = default)
    {
        if (PathOf(key) is not { } path || !File.Exists(path))
        {
            return Task.FromResult<StoredObjectInfo?>(null);
        }

        return Task.FromResult<StoredObjectInfo?>(new StoredObjectInfo(key, ImageType.ContentTypeOf(key), new FileInfo(path).Length));
    }

    public Task<Result> DeleteAsync(string key, CancellationToken cancellationToken = default)
    {
        if (PathOf(key) is not { } path)
        {
            return Task.FromResult(Result.Success());
        }

        try
        {
            File.Delete(path);
            return Task.FromResult(Result.Success());
        }
        catch (IOException)
        {
            return Task.FromResult<Result>(StorageErrors.Unavailable);
        }
    }

    public Uri GetReadUrl(string key, DateTimeOffset expiresAtUtc)
    {
        var expires = expiresAtUtc.ToUnixTimeSeconds();
        var signature = _signer.Sign(key, expires);
        return new Uri(
            string.Create(CultureInfo.InvariantCulture, $"{ContentPath}{key}?exp={expires}&sig={signature}"),
            UriKind.Relative);
    }

    /// <summary>The full path of a valid key inside the root; null for anything else.</summary>
    internal string? PathOf(string? key)
    {
        if (!ObjectKeys.IsValid(key))
        {
            return null;
        }

        var path = Path.GetFullPath(Path.Combine(_root, key!.Replace('/', Path.DirectorySeparatorChar)));
        return path.StartsWith(_root + Path.DirectorySeparatorChar, StringComparison.Ordinal) ? path : null;
    }
}
