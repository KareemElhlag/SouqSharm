using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SouqSharm.SharedKernel.Infrastructure.Persistence;
using SouqSharm.SharedServices.Storage.Application.Abstractions;
using SouqSharm.SharedServices.Storage.Application.Domain;

namespace SouqSharm.SharedServices.Storage.Infrastructure.Persistence;

/// <summary>Schema "storage": one row per stored object (the bytes live in the provider).</summary>
public sealed class StorageDbContext(DbContextOptions<StorageDbContext> options) : ModuleDbContext(options), IStorageUnitOfWork
{
    public const string SchemaName = "storage";

    public DbSet<StoredObject> StoredObjects => Set<StoredObject>();

    protected override string Schema => SchemaName;
}

internal sealed class StoredObjectConfiguration : IEntityTypeConfiguration<StoredObject>
{
    public void Configure(EntityTypeBuilder<StoredObject> builder)
    {
        builder.ToTable("stored_objects");
        builder.HasKey(o => o.Id);
        builder.Property(o => o.Id).ValueGeneratedNever();
        builder.Property(o => o.Key).HasMaxLength(ObjectKeys.MaxLength).IsRequired();
        builder.HasIndex(o => o.Key).IsUnique().HasDatabaseName("ux_stored_objects_key");
        builder.Property(o => o.Purpose).HasMaxLength(40).IsRequired();
        builder.Property(o => o.FileName).HasMaxLength(StoredObject.MaxFileNameLength).IsRequired();
        builder.Property(o => o.ContentType).HasMaxLength(100).IsRequired();
        builder.Property(o => o.Sha256).HasMaxLength(64).IsFixedLength().IsRequired();
        builder.Property(o => o.State).HasConversion<string>().HasMaxLength(20);

        // "My uploads nobody uses yet" and the clean-up (state + age).
        builder.HasIndex(o => new { o.OwnerUserId, o.State });
        builder.HasIndex(o => new { o.State, o.CreatedAtUtc });
    }
}

internal sealed class StoredObjectRepository(StorageDbContext context) : IStoredObjectRepository
{
    public Task<StoredObject?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.StoredObjects.FirstOrDefaultAsync(o => o.Id == id, cancellationToken);

    public Task<StoredObject?> GetByKeyAsync(string key, CancellationToken cancellationToken = default) =>
        context.StoredObjects.FirstOrDefaultAsync(o => o.Key == key, cancellationToken);

    public async Task<IReadOnlyList<StoredObject>> ListByKeysAsync(IReadOnlyCollection<string> keys, CancellationToken cancellationToken = default) =>
        await context.StoredObjects.Where(o => keys.Contains(o.Key)).ToListAsync(cancellationToken).ConfigureAwait(false);

    public async Task<IReadOnlyList<StoredObject>> ListUnclaimedAsync(Guid ownerUserId, CancellationToken cancellationToken = default) =>
        await context.StoredObjects.AsNoTracking()
            .Where(o => o.OwnerUserId == ownerUserId && o.State == StoredObjectState.Uploaded)
            .OrderByDescending(o => o.CreatedAtUtc)
            .Take(200)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public void Add(StoredObject storedObject) => context.StoredObjects.Add(storedObject);
}
