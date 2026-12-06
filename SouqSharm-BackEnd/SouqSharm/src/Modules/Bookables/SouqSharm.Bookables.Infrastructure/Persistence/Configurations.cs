using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SouqSharm.Bookables.Domain.Bookings;
using SouqSharm.Bookables.Domain.Catalog;
using SouqSharm.Bookables.Domain.Categories;
using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Infrastructure.Persistence;

namespace SouqSharm.Bookables.Infrastructure.Persistence;

internal sealed class BookableCategoryConfiguration : IEntityTypeConfiguration<BookableCategory>
{
    public void Configure(EntityTypeBuilder<BookableCategory> builder)
    {
        builder.ToTable("bookable_categories");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Property(c => c.Kind).HasConversion<string>().HasMaxLength(20);
        builder.Property(c => c.Slug).HasMaxLength(BookableCategory.MaxSlugLength).IsRequired();
        builder.HasIndex(c => new { c.Kind, c.Slug }).IsUnique().HasDatabaseName(BookablesConstraints.UniqueCategorySlug);
        builder.Property(c => c.Name).IsRequired();
        builder.HasOne<BookableCategory>().WithMany().HasForeignKey(c => c.ParentId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class BookableConfiguration : IEntityTypeConfiguration<Bookable>
{
    public void Configure(EntityTypeBuilder<Bookable> builder)
    {
        builder.ToTable("bookables", t => t.HasCheckConstraint("ck_bookables_duration", "duration_minutes IS NULL OR duration_minutes > 0"));
        builder.HasKey(b => b.Id);
        builder.Property(b => b.Id).ValueGeneratedNever();

        builder.Property(b => b.Kind).HasConversion<string>().HasMaxLength(20);
        builder.HasOne<BookableCategory>().WithMany().HasForeignKey(b => b.CategoryId).OnDelete(DeleteBehavior.Restrict);
        builder.Property(b => b.Content).IsRequired();
        builder.MapMoney(b => b.Price);
        builder.Property(b => b.PriceUnit).HasConversion<string>().HasMaxLength(20);
        builder.Property(b => b.DeliveryMode).HasConversion<string>().HasMaxLength(20);
        builder.Property(b => b.Latitude).HasPrecision(9, 6);
        builder.Property(b => b.Longitude).HasPrecision(9, 6);
        builder.Property(b => b.AreaCode).HasMaxLength(BookableLocation.MaxAreaCodeLength);
        builder.Property(b => b.Details).HasColumnName("details").IsRequired();
        builder.Property(b => b.SearchText).HasMaxLength(Bookable.MaxSearchTextLength).IsRequired();
        builder.MapApproval(b => b.Approval);

        builder.Property<List<MediaItem>>("_media")
            .HasField("_media")
            .UsePropertyAccessMode(PropertyAccessMode.Field)
            .HasColumnName("media")
            .HasConversion(new MediaListConverter(), MediaListConverter.Comparer)
            .HasColumnType("jsonb")
            .IsRequired();
        builder.Ignore(b => b.Media);
        builder.Ignore(b => b.Location);
        builder.Ignore(b => b.IsVisible);

        // Columns used to filter stay columns (plan section 4). A GIN index on details comes only with a real filter on it.
        builder.HasIndex(b => new { b.StoreId, b.Kind });
        builder.HasIndex(b => b.CategoryId);
        builder.HasIndex(b => b.SearchText);
        builder.HasIndex(b => new { b.Kind, b.AreaCode });
        builder.HasIndex(b => b.LastIntakeOn);
    }
}

internal sealed class BookingRequestConfiguration : IEntityTypeConfiguration<BookingRequest>
{
    public void Configure(EntityTypeBuilder<BookingRequest> builder)
    {
        builder.ToTable("booking_requests", t => t.HasCheckConstraint("ck_booking_requests_people", "people > 0"));
        builder.HasKey(b => b.Id);
        builder.Property(b => b.Id).ValueGeneratedNever();

        builder.Property(b => b.Number).HasMaxLength(20).IsRequired();
        builder.HasIndex(b => b.Number).IsUnique().HasDatabaseName(BookablesConstraints.UniqueBookingNumber);
        builder.Property(b => b.IdempotencyKey).HasMaxLength(BookingRequest.MaxKeyLength).IsRequired();
        builder.HasIndex(b => new { b.CustomerId, b.IdempotencyKey }).IsUnique().HasDatabaseName(BookablesConstraints.UniqueBookingKey);
        builder.Property(b => b.CustomerName).HasMaxLength(200).IsRequired();
        builder.Property(b => b.CustomerLanguage).HasMaxLength(10).IsRequired();
        builder.Property(b => b.StoreNumber).HasMaxLength(20).IsRequired();
        builder.Property(b => b.Kind).HasConversion<string>().HasMaxLength(20);
        builder.Property(b => b.BookableName).IsRequired();
        builder.Property(b => b.PriceUnit).HasConversion<string>().HasMaxLength(20);
        builder.Property(b => b.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(b => b.Notes).HasMaxLength(BookingRequest.MaxNotesLength);
        builder.MapMoney(b => b.UnitPrice);
        builder.MapMoney(b => b.Total);

        builder.Property<List<BookedOption>>("_options")
            .HasField("_options")
            .UsePropertyAccessMode(PropertyAccessMode.Field)
            .HasColumnName("options")
            .HasConversion(new BookedOptionsConverter(), BookedOptionsConverter.Comparer)
            .HasColumnType("jsonb")
            .IsRequired();
        builder.Property<List<BookingStatusChange>>("_statusLog")
            .HasField("_statusLog")
            .UsePropertyAccessMode(PropertyAccessMode.Field)
            .HasColumnName("status_log")
            .HasConversion(new StatusLogConverter(), StatusLogConverter.Comparer)
            .HasColumnType("jsonb")
            .IsRequired();
        builder.Ignore(b => b.Options);
        builder.Ignore(b => b.StatusLog);
        builder.Ignore(b => b.IsOpen);

        builder.HasIndex(b => new { b.Status, b.CreatedAtUtc });
        builder.HasIndex(b => new { b.StoreId, b.CreatedAtUtc });
        builder.HasIndex(b => new { b.CustomerId, b.CreatedAtUtc });
    }
}

/// <summary>Database names of the Bookables unique indexes.</summary>
public static class BookablesConstraints
{
    public const string UniqueCategorySlug = "ux_bookable_categories_kind_slug";
    public const string UniqueBookingNumber = "ux_booking_requests_number";
    public const string UniqueBookingKey = "ux_booking_requests_customer_key";
}
