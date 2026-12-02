using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using SouqSharm.Reviews.Application.Abstractions;
using SouqSharm.Reviews.Domain.Reviews;
using SouqSharm.SharedKernel.Infrastructure.Persistence;

namespace SouqSharm.Reviews.Infrastructure.Persistence;

/// <summary>Reviews tables in schema "reviews": reviews and the per-target rating summaries.</summary>
public sealed class ReviewsDbContext(DbContextOptions<ReviewsDbContext> options) : ModuleDbContext(options), IReviewsUnitOfWork
{
    public const string SchemaName = "reviews";

    public DbSet<Review> Reviews => Set<Review>();

    internal DbSet<RatingSummaryRow> RatingSummaries => Set<RatingSummaryRow>();

    protected override string Schema => SchemaName;

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        base.ConfigureConventions(configurationBuilder);
        configurationBuilder.Properties<ReviewId>().HaveConversion<ReviewIdConverter>();
    }
}

internal sealed class ReviewIdConverter() : ValueConverter<ReviewId, Guid>(id => id.Value, value => new ReviewId(value));

/// <summary>reviews.rating_summaries: count and sum per target, only ever changed by an atomic upsert.</summary>
internal sealed class RatingSummaryRow
{
    public string Target { get; set; } = string.Empty;

    public Guid TargetId { get; set; }

    public int Count { get; set; }

    public int Sum { get; set; }
}

internal sealed class ReviewConfiguration : IEntityTypeConfiguration<Review>
{
    public void Configure(EntityTypeBuilder<Review> builder)
    {
        builder.ToTable("reviews", t => t.HasCheckConstraint("ck_reviews_rating", "rating between 1 and 5"));
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.Target).HasConversion<string>().HasMaxLength(20);
        builder.Property(r => r.Comment).HasMaxLength(Review.MaxCommentLength);
        builder.Property(r => r.RemovedReason).HasMaxLength(Review.MaxReasonLength);
        builder.Ignore(r => r.Counts);

        // One review per customer per target; a removed one stays and keeps the slot (Q10).
        builder.HasIndex(r => new { r.Target, r.TargetId, r.CustomerId }).IsUnique().HasDatabaseName(ReviewsConstraints.UniqueReview);
        builder.HasIndex(r => new { r.Target, r.TargetId, r.CreatedAtUtc });
        builder.HasIndex(r => new { r.StoreId, r.CreatedAtUtc });
    }
}

internal sealed class RatingSummaryConfiguration : IEntityTypeConfiguration<RatingSummaryRow>
{
    public void Configure(EntityTypeBuilder<RatingSummaryRow> builder)
    {
        builder.ToTable("rating_summaries");
        builder.HasKey(r => new { r.Target, r.TargetId });
        builder.Property(r => r.Target).HasMaxLength(20);
    }
}

public static class ReviewsConstraints
{
    public const string UniqueReview = "ux_reviews_target_customer";
}
