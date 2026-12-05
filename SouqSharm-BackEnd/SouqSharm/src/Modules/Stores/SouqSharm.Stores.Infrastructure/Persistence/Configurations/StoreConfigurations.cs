using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SouqSharm.SharedKernel.Infrastructure.Persistence;
using SouqSharm.Stores.Domain.Categories;
using SouqSharm.Stores.Domain.Stores;

namespace SouqSharm.Stores.Infrastructure.Persistence.Configurations;

internal sealed class StoreCategoryConfiguration : IEntityTypeConfiguration<StoreCategory>
{
    public void Configure(EntityTypeBuilder<StoreCategory> builder)
    {
        builder.ToTable("store_categories");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Property(c => c.Slug).HasMaxLength(StoreCategory.MaxSlugLength).IsRequired();
        builder.HasIndex(c => c.Slug).IsUnique().HasDatabaseName(StoresConstraints.UniqueCategorySlug);
        builder.Property(c => c.Name).IsRequired();
        builder.Property(c => c.DefaultCapabilities).HasConversion<int>();
    }
}

internal sealed class StoreConfiguration : IEntityTypeConfiguration<Store>
{
    public const string StoreIdProperty = "StoreId";

    public void Configure(EntityTypeBuilder<Store> builder)
    {
        builder.ToTable("stores");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();

        builder.Property(s => s.Number).IsRequired();
        builder.Property(s => s.SearchText).HasMaxLength(2000).IsRequired();
        builder.HasIndex(s => s.SearchText);
        builder.HasIndex(s => s.Number).IsUnique().HasDatabaseName(StoresConstraints.UniqueStoreNumber);
        builder.Property(s => s.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(s => s.Capabilities).HasConversion<int>();
        builder.Property(s => s.Currency).IsRequired();
        builder.HasOne<StoreCategory>().WithMany().HasForeignKey(s => s.CategoryId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(s => new { s.Status, s.CategoryId });

        builder.ComplexProperty(s => s.DirectContact!, contact =>
        {
            contact.Property(c => c.Phone).HasMaxLength(20);
            contact.Property(c => c.Address).HasMaxLength(DirectContact.MaxAddressLength);
        });
        builder.ComplexProperty(s => s.Location!, location =>
        {
            location.Property(l => l.Latitude);
            location.Property(l => l.Longitude);
            location.Property(l => l.Address).HasMaxLength(StoreLocation.MaxAddressLength);
        });

        builder.Ignore(s => s.Owner);
        builder.Ignore(s => s.PendingProfileEdit);
        builder.Ignore(s => s.IsActive);
        builder.Ignore(s => s.VisibleMedia);
        builder.Ignore(s => s.PendingMedia);

        Children(builder.HasMany(s => s.StatusHistory).WithOne());
        Children(builder.HasMany(s => s.Members).WithOne());
        Children(builder.HasMany(s => s.ProfileRevisions).WithOne());
        Children(builder.HasMany(s => s.Media).WithOne());
        builder.Navigation(s => s.StatusHistory).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(s => s.Members).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(s => s.ProfileRevisions).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(s => s.Media).UsePropertyAccessMode(PropertyAccessMode.Field);
    }

    private static void Children<TChild>(ReferenceCollectionBuilder<Store, TChild> relation)
        where TChild : class =>
        relation.HasForeignKey(StoreIdProperty).OnDelete(DeleteBehavior.Cascade);
}

internal sealed class StoreStatusChangeConfiguration : IEntityTypeConfiguration<StoreStatusChange>
{
    public void Configure(EntityTypeBuilder<StoreStatusChange> builder)
    {
        builder.ToTable("store_status_log");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Property(c => c.From).HasConversion<string>().HasMaxLength(20);
        builder.Property(c => c.To).HasConversion<string>().HasMaxLength(20);
        builder.Property(c => c.Reason).HasMaxLength(Store.MaxReasonLength);
    }
}

internal sealed class StoreMembershipConfiguration : IEntityTypeConfiguration<StoreMembership>
{
    public void Configure(EntityTypeBuilder<StoreMembership> builder)
    {
        builder.ToTable("store_memberships");
        builder.HasKey(m => m.Id);
        builder.Property(m => m.Id).ValueGeneratedNever();
        builder.Property(m => m.Role).HasConversion<string>().HasMaxLength(20);

        // One merchant, one store; one owner per store (decision 1). Racing links end here as 409.
        builder.HasIndex(m => m.UserId).IsUnique().HasDatabaseName(StoresConstraints.UniqueMemberUser);
        builder.HasIndex(StoreConfiguration.StoreIdProperty, nameof(StoreMembership.Role))
            .IsUnique()
            .HasFilter("role = 'Owner'")
            .HasDatabaseName(StoresConstraints.UniqueStoreOwner);
    }
}

internal sealed class ProfileRevisionConfiguration : IEntityTypeConfiguration<ProfileRevision>
{
    public void Configure(EntityTypeBuilder<ProfileRevision> builder)
    {
        builder.ToTable("store_profile_revisions");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.Proposed).IsRequired();
        builder.MapApproval(r => r.Approval);
    }
}

internal sealed class StoreMediaConfiguration : IEntityTypeConfiguration<StoreMedia>
{
    public void Configure(EntityTypeBuilder<StoreMedia> builder)
    {
        builder.ToTable("store_media");
        builder.HasKey(m => m.Id);
        builder.Property(m => m.Id).ValueGeneratedNever();
        builder.Property(m => m.Role).HasConversion<string>().HasMaxLength(20);
        builder.ComplexProperty(m => m.Item, item =>
        {
            item.Property(i => i.FileKey).HasMaxLength(SouqSharm.SharedKernel.Domain.MediaItem.MaxKeyLength);
            item.Property(i => i.Kind).HasConversion<string>().HasMaxLength(20);
            item.Property(i => i.SortOrder);
        });
        builder.MapApproval(m => m.Approval);
    }
}

/// <summary>Database names of the Stores unique indexes (mapped to errors in AddStoresModule).</summary>
public static class StoresConstraints
{
    public const string UniqueCategorySlug = "ux_store_categories_slug";
    public const string UniqueStoreNumber = "ux_stores_number";
    public const string UniqueMemberUser = "ux_store_memberships_user_id";
    public const string UniqueStoreOwner = "ux_store_memberships_store_owner";
}
