using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SouqSharm.Identity.Application.Abstractions;
using SouqSharm.Identity.Domain.Stores;
using SouqSharm.Identity.Domain.Users;
using SouqSharm.Identity.Infrastructure.ActivityTypes;

namespace SouqSharm.Identity.Infrastructure.Persistence.Configurations;

internal sealed class StoreConfiguration : IEntityTypeConfiguration<Store>
{
    public void Configure(EntityTypeBuilder<Store> builder)
    {
        builder.ToTable("stores");

        builder.Property(s => s.StoreNumber).HasMaxLength(20).IsRequired();
        builder.HasIndex(s => s.StoreNumber).IsUnique().HasDatabaseName(IdentityConstraints.UniqueStoreNumber);

        builder.Property(s => s.StoreName).IsRequired();
        builder.Property(s => s.OwnerName).HasMaxLength(Store.MaxOwnerNameLength).IsRequired();
        builder.Property(s => s.CommercialRegistrationNo).HasMaxLength(50);
        builder.Property(s => s.TaxNumber).HasMaxLength(50);
        builder.Property(s => s.City).HasMaxLength(100);
        builder.Property(s => s.Address).HasMaxLength(300);
        builder.Property(s => s.LogoFileKey).HasMaxLength(500);
        builder.Property(s => s.CoverFileKey).HasMaxLength(500);
        builder.Property(s => s.RejectionReason).HasMaxLength(1000);
        builder.Property(s => s.VerificationStatus).HasConversion<string>().HasMaxLength(30);

        // Admin review queue: pending stores by submission time.
        builder.HasIndex(s => new { s.VerificationStatus, s.SubmittedAtUtc });

        builder.HasMany(s => s.Activities)
            .WithOne()
            .HasForeignKey(StoreActivityConfiguration.StoreIdProperty)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(s => s.Activities).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class StoreActivityConfiguration : IEntityTypeConfiguration<StoreActivity>
{
    /// <summary>Shadow FK to stores.id (snake_case: store_id).</summary>
    public const string StoreIdProperty = "StoreId";

    public void Configure(EntityTypeBuilder<StoreActivity> builder)
    {
        builder.ToTable("store_activities");

        // A store has each activity once: key = (store_id, activity_code).
        builder.Property<UserId>(StoreIdProperty);
        builder.HasKey(StoreIdProperty, nameof(StoreActivity.Id));
        builder.Property(a => a.Id).HasColumnName("activity_code").ValueGeneratedNever();
        builder.Ignore(a => a.Code);

        builder.Property(a => a.Status).HasConversion<string>().HasMaxLength(30);
        builder.Property(a => a.RejectionReason).HasMaxLength(1000);

        // Only known activity types; and "which stores do restaurants?" stays an index lookup.
        builder.HasOne<ActivityType>()
            .WithMany()
            .HasForeignKey(a => a.Id)
            .HasPrincipalKey(t => t.Code)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(a => new { a.Id, a.Status });
    }
}
