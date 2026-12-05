using System.Text.Json;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Results;
using SouqSharm.SharedServices.Contracts.Providers;
using SouqSharm.SharedServices.Contracts.Storage;
using SouqSharm.SharedServices.Storage.Application;
using SouqSharm.SharedServices.Storage.Application.Abstractions;
using SouqSharm.SharedServices.Storage.Application.Domain;
using SouqSharm.SharedServices.Storage.Application.Errors;
using SouqSharm.SharedServices.Storage.Application.Uploads;
using SouqSharm.SharedServices.Storage.Infrastructure.Local;

namespace SouqSharm.SharedServices.Storage.Tests;

public sealed class StoredObjectTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 5, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid Owner = Guid.Parse("0197b000-0000-7000-8000-000000000010");

    private static StoredObject Upload(string? name = "logo.png") =>
        StoredObject.Upload(StoragePurposes.StoreMedia, Owner, name, ImageType.Png, 1234, new string('a', 64), Now);

    [Fact]
    public void Upload_GeneratesTheKey_NeverFromTheClientName()
    {
        var stored = Upload("../../etc/passwd");

        Assert.Matches("^store-media/2026/12/[0-9a-f]{32}\\.png$", stored.Key);
        Assert.True(ObjectKeys.IsValid(stored.Key));
        Assert.Equal("passwd", stored.FileName);
        Assert.Equal(StoredObjectState.Uploaded, stored.State);
    }

    [Fact]
    public void Attach_ChecksOwnerAndPurpose_AndIsRepeatable()
    {
        var stored = Upload();

        Assert.Equal(StorageErrorCodes.File.NotOwner, stored.Attach(Guid.NewGuid(), StoragePurposes.StoreMedia, Now).Error.Code);
        Assert.Equal(StorageErrorCodes.File.PurposeMismatch, stored.Attach(Owner, StoragePurposes.ProductMedia, Now).Error.Code);
        Assert.True(stored.Attach(Owner, StoragePurposes.StoreMedia, Now).IsSuccess);
        Assert.True(stored.Attach(Owner, StoragePurposes.StoreMedia, Now.AddMinutes(1)).IsSuccess);
        Assert.Equal((StoredObjectState.Attached, Now), (stored.State, stored.AttachedAtUtc!.Value));
    }

    [Fact]
    public void OwnerDelete_OnlyForUnusedUploads_OfTheOwner()
    {
        var attached = Upload();
        attached.Attach(Owner, StoragePurposes.StoreMedia, Now);
        var unused = Upload();

        Assert.Equal(StorageErrorCodes.File.InUse, attached.DeleteByOwner(Owner, Now).Error.Code);
        Assert.Equal(StorageErrorCodes.File.NotFound, unused.DeleteByOwner(Guid.NewGuid(), Now).Error.Code);
        Assert.True(unused.DeleteByOwner(Owner, Now).IsSuccess);
        Assert.Equal(StoredObjectState.Released, unused.State);
        Assert.Equal(StorageErrorCodes.File.NotFound, unused.Attach(Owner, StoragePurposes.StoreMedia, Now).Error.Code);
    }

    [Theory]
    [InlineData("store-media/2026/12/0197c1d2e3f4a5b6c7d8e9f0a1b2c3d4.png", true)]
    [InlineData("store-media/2026/12/../../../secret.png", false)]
    [InlineData("/etc/passwd", false)]
    [InlineData("store-media/2026/12/0197C1D2E3F4A5B6C7D8E9F0A1B2C3D4.png", false)]
    [InlineData("", false)]
    public void Keys_AreValidatedBeforeAnyUse(string key, bool valid)
    {
        Assert.Equal(valid, ObjectKeys.IsValid(key));
    }
}

public sealed class ImageTypeTests
{
    [Fact]
    public void Detects_TheRealType_FromTheBytes()
    {
        Assert.Equal(ImageType.Jpeg, ImageType.Detect([0xFF, 0xD8, 0xFF, 0xE0, 0, 0, 0, 0, 0, 0, 0, 0]));
        Assert.Equal(ImageType.Png, ImageType.Detect(Samples.Png));
        Assert.Equal(ImageType.Webp, ImageType.Detect("RIFF\0\0\0\0WEBP"u8));
        Assert.Null(ImageType.Detect("%PDF-1.7 hello"u8));
        Assert.Null(ImageType.Detect("<svg xmlns="u8));
    }
}

public sealed class LinkSignerTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 5, 10, 0, 0, TimeSpan.Zero);
    private static readonly HmacObjectLinkSigner Signer = new(new StorageSettings { SigningKey = Convert.ToBase64String(new byte[32]) });

    [Fact]
    public void Signature_IsBoundToKeyAndExpiry()
    {
        const string key = "store-media/2026/12/0197c1d2e3f4a5b6c7d8e9f0a1b2c3d4.png";
        var expires = Now.AddHours(1).ToUnixTimeSeconds();
        var signature = Signer.Sign(key, expires);

        Assert.True(Signer.IsValid(key, expires, signature, Now));
        Assert.False(Signer.IsValid(key, expires + 1, signature, Now));
        Assert.False(Signer.IsValid(key.Replace(".png", ".jpg", StringComparison.Ordinal), expires, signature, Now));
        Assert.False(Signer.IsValid(key, expires, signature, Now.AddHours(2)));
        Assert.False(Signer.IsValid(key, expires, null, Now));
    }

    [Fact]
    public void ShortKeys_AreRefused()
    {
        Assert.Throws<InvalidOperationException>(() => new HmacObjectLinkSigner(new StorageSettings { SigningKey = Convert.ToBase64String(new byte[8]) }));
    }
}

public sealed class LocalObjectStorageTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 5, 10, 0, 0, TimeSpan.Zero);
    private readonly string _root = Path.Combine(Path.GetTempPath(), "souq-storage-" + Guid.NewGuid().ToString("N"));
    private readonly LocalObjectStorage _storage;

    public LocalObjectStorageTests()
    {
        var settings = new StorageSettings { LocalRootPath = _root, SigningKey = Convert.ToBase64String(new byte[32]) };
        _storage = new LocalObjectStorage(settings, new HmacObjectLinkSigner(settings));
    }

    [Fact]
    public async Task Put_Read_Delete_RoundTrip()
    {
        const string key = "product-media/2026/12/0197c1d2e3f4a5b6c7d8e9f0a1b2c3d4.png";
        var ct = TestContext.Current.CancellationToken;

        var put = await _storage.PutAsync(new ObjectPut(key, "image/png", new MemoryStream(Samples.Png)), ct);
        var again = await _storage.PutAsync(new ObjectPut(key, "image/png", new MemoryStream(Samples.Png)), ct);
        var head = await _storage.HeadAsync(key, ct);
        var opened = await _storage.OpenReadAsync(key, ct);
        await opened.Value.DisposeAsync();
        await _storage.DeleteAsync(key, ct);

        Assert.Equal(Samples.Png.Length, put.Value.SizeInBytes);
        Assert.True(again.IsFailure);
        Assert.Equal(("image/png", (long)Samples.Png.Length), (head!.ContentType, head.SizeInBytes));
        Assert.Null(await _storage.HeadAsync(key, ct));
    }

    [Fact]
    public void Paths_StayInsideTheRoot()
    {
        Assert.Null(_storage.PathOf("../outside.png"));
        Assert.Null(_storage.PathOf("store-media/2026/12/..%2F..%2Fx.png"));
        Assert.StartsWith(Path.GetFullPath(_root), _storage.PathOf("store-media/2026/12/0197c1d2e3f4a5b6c7d8e9f0a1b2c3d4.webp")!, StringComparison.Ordinal);
    }

    [Fact]
    public void ReadUrl_PointsAtTheSignedContentEndpoint()
    {
        var url = _storage.GetReadUrl("store-media/2026/12/0197c1d2e3f4a5b6c7d8e9f0a1b2c3d4.png", Now.AddHours(1)).ToString();

        Assert.StartsWith("/api/files/content/store-media/2026/12/", url, StringComparison.Ordinal);
        Assert.Contains("exp=", url, StringComparison.Ordinal);
        Assert.Contains("&sig=", url, StringComparison.Ordinal);
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }
}

public sealed class UploadHandlerTests
{
    private static readonly Guid Owner = Guid.Parse("0197b000-0000-7000-8000-000000000010");
    private readonly FakeStorage _storage = new();
    private readonly FakeObjects _objects = new();
    private readonly StorageSettings _settings = new() { MaxUploadBytes = 1024, SigningKey = Convert.ToBase64String(new byte[32]) };

    private UploadFileHandler Handler() => new(new Registry(_storage), _objects, _objects, _settings, new FixedClock());

    [Fact]
    public async Task Upload_StoresTheBytes_AndTheRecord()
    {
        var result = await Handler().HandleAsync(new UploadFileCommand(Owner, StoragePurposes.ProductMedia, "shirt.png", new MemoryStream(Samples.Png)), TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal("image/png", result.Value.ContentType);
        Assert.Single(_storage.Keys);
        Assert.Equal(StoredObjectState.Uploaded, Assert.Single(_objects.Items).State);
    }

    [Theory]
    [InlineData("bad-purpose", StorageErrorCodes.Upload.PurposeInvalid)]
    [InlineData(StoragePurposes.StoreMedia, StorageErrorCodes.Upload.TypeNotAllowed)]
    public async Task Upload_RefusesWrongPurposeOrType(string purpose, string code)
    {
        var result = await Handler().HandleAsync(new UploadFileCommand(Owner, purpose, "x.png", new MemoryStream("not an image"u8.ToArray())), TestContext.Current.CancellationToken);

        Assert.Equal(code, result.Error.Code);
        Assert.Empty(_storage.Keys);
    }

    [Fact]
    public async Task Upload_RefusesTooLarge_EvenIfTheNameLooksFine()
    {
        var big = Samples.Png.Concat(new byte[2048]).ToArray();

        var result = await Handler().HandleAsync(new UploadFileCommand(Owner, StoragePurposes.StoreMedia, "x.png", new MemoryStream(big)), TestContext.Current.CancellationToken);

        Assert.Equal(StorageErrorCodes.Upload.TooLarge, result.Error.Code);
    }

    [Fact]
    public async Task Upload_WithoutAFile_IsRefused()
    {
        var result = await Handler().HandleAsync(new UploadFileCommand(Owner, StoragePurposes.StoreMedia, null, null), TestContext.Current.CancellationToken);

        Assert.Equal(StorageErrorCodes.Upload.FileRequired, result.Error.Code);
    }

    [Fact]
    public void Catalog_AndCodes_Match()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Errors", "Storage.errors.json");
        using var json = JsonDocument.Parse(File.ReadAllText(path));
        var inCatalog = json.RootElement.GetProperty("errors").EnumerateObject().Select(p => p.Name).Order().ToList();
        var inCode = typeof(StorageErrorCodes).GetNestedTypes()
            .SelectMany(t => t.GetFields())
            .Select(f => (string)f.GetRawConstantValue()!)
            .Order()
            .ToList();

        Assert.Equal(inCatalog, inCode);
    }

    private sealed class FixedClock : IClock
    {
        public DateTimeOffset UtcNow { get; } = new(2026, 12, 5, 10, 0, 0, TimeSpan.Zero);
    }

    private sealed class Registry(IObjectStorage storage) : IProviderRegistry<IObjectStorage>
    {
        public IObjectStorage Default => storage;

        public IReadOnlyCollection<IObjectStorage> All => [storage];

        public IObjectStorage Get(string name) => storage;

        public bool TryGet(string name, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out IObjectStorage? provider)
        {
            provider = storage;
            return true;
        }
    }

    private sealed class FakeStorage : IObjectStorage
    {
        public List<string> Keys { get; } = [];

        public string Name => "fake";

        public Task<Result<StoredObjectInfo>> PutAsync(ObjectPut put, CancellationToken cancellationToken = default)
        {
            Keys.Add(put.Key);
            return Task.FromResult(Result.Success(new StoredObjectInfo(put.Key, put.ContentType, put.Content.Length)));
        }

        public Task<Result<Stream>> OpenReadAsync(string key, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success<Stream>(new MemoryStream()));

        public Task<StoredObjectInfo?> HeadAsync(string key, CancellationToken cancellationToken = default) => Task.FromResult<StoredObjectInfo?>(null);

        public Task<Result> DeleteAsync(string key, CancellationToken cancellationToken = default)
        {
            Keys.Remove(key);
            return Task.FromResult(Result.Success());
        }

        public Uri GetReadUrl(string key, DateTimeOffset expiresAtUtc) => new("/files/" + key, UriKind.Relative);
    }

    private sealed class FakeObjects : IStoredObjectRepository, IStorageUnitOfWork
    {
        public List<StoredObject> Items { get; } = [];

        public Task<StoredObject?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult(Items.FirstOrDefault(o => o.Id == id));

        public Task<StoredObject?> GetByKeyAsync(string key, CancellationToken cancellationToken = default) => Task.FromResult(Items.FirstOrDefault(o => o.Key == key));

        public Task<IReadOnlyList<StoredObject>> ListByKeysAsync(IReadOnlyCollection<string> keys, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<StoredObject>>(Items.Where(o => keys.Contains(o.Key)).ToList());

        public Task<IReadOnlyList<StoredObject>> ListUnclaimedAsync(Guid ownerUserId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<StoredObject>>(Items.Where(o => o.OwnerUserId == ownerUserId && o.State == StoredObjectState.Uploaded).ToList());

        public void Add(StoredObject storedObject) => Items.Add(storedObject);

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => Task.FromResult(1);

        public Task<TResult> ExecuteInTransactionAsync<TResult>(Func<CancellationToken, Task<TResult>> operation, TransactionOptions? options = null, CancellationToken cancellationToken = default) =>
            operation(cancellationToken);

        public void EnqueuePostCommitAction(Func<CancellationToken, Task> action)
        {
        }

        public Task LockForUpdateAsync<TEntity>(TEntity entity, TimeSpan? timeout = null, CancellationToken cancellationToken = default)
            where TEntity : class => Task.CompletedTask;

        public Task AcquireAdvisoryLockAsync(string key, TimeSpan? timeout = null, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task ReloadAsync<TEntity>(TEntity entity, CancellationToken cancellationToken = default)
            where TEntity : class => Task.CompletedTask;
    }
}

internal static class Samples
{
    public static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, 0x49, 0x48, 0x44, 0x52];
}
