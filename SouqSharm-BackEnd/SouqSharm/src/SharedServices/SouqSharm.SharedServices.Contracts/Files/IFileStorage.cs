using SouqSharm.SharedKernel.Results;
using SouqSharm.SharedServices.Contracts.Providers;

namespace SouqSharm.SharedServices.Contracts.Files;

/// <summary>Stores and serves uploaded files (local disk now; S3/Azure Blob later via another provider).</summary>
public interface IFileStorage : IProvider
{
    Task<Result<StoredFile>> SaveAsync(FileUpload file, CancellationToken cancellationToken = default);

    Task<Result<Stream>> OpenReadAsync(string fileKey, CancellationToken cancellationToken = default);

    Task<Result> DeleteAsync(string fileKey, CancellationToken cancellationToken = default);

    /// <summary>A URL the client can download from; expiring when the provider supports it.</summary>
    Task<Result<Uri>> GetUrlAsync(string fileKey, TimeSpan? expiresIn = null, CancellationToken cancellationToken = default);
}

/// <param name="Container">Logical folder, e.g. "business-logos", "resumes".</param>
public sealed record FileUpload(string FileName, string ContentType, Stream Content, string Container);

/// <param name="Key">Provider-independent key saved in the database instead of a path or URL.</param>
public sealed record StoredFile(string Key, string FileName, string ContentType, long SizeInBytes, string Provider);
