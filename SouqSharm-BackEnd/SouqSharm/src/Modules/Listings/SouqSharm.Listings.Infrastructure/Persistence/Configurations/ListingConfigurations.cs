using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SouqSharm.Listings.Domain.Categories;
using SouqSharm.Listings.Domain.Offers;
using SouqSharm.Listings.Domain.Products;
using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Infrastructure.Persistence;

namespace SouqSharm.Listings.Infrastructure.Persistence.Configurations;

internal sealed class ProductCategoryConfiguration : IEntityTypeConfiguration<ProductCategory>
{
    public void Configure(EntityTypeBuilder<ProductCategory> builder)
    {
        builder.ToTable("product_categories");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Property(c => c.Slug).HasMaxLength(ProductCategory.MaxSlugLength).IsRequired();
        builder.HasIndex(c => c.Slug).IsUnique().HasDatabaseName(ListingsConstraints.UniqueCategorySlug);
        builder.Property(c => c.Name).IsRequired();
        builder.HasOne<ProductCategory>().WithMany().HasForeignKey(c => c.ParentId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public const string ProductIdProperty = "ProductId";

    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.ToTable("products");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();

        builder.Property(p => p.StoreId);
        builder.HasOne<ProductCategory>().WithMany().HasForeignKey(p => p.CategoryId).OnDelete(DeleteBehavior.Restrict);
        builder.Property(p => p.Content).IsRequired();
        builder.Property(p => p.SearchText).HasMaxLength(Product.MaxSearchTextLength).IsRequired();
        builder.HasIndex(p => p.SearchText);
        builder.MapMoney(p => p.Price);
        builder.MapApproval(p => p.Approval);

        builder.Property<List<MediaItem>>("_media")
            .HasField("_media")
            .UsePropertyAccessMode(PropertyAccessMode.Field)
            .HasColumnName("media")
            .HasConversion(new MediaListConverter(), MediaListConverter.Comparer)
            .HasColumnType("jsonb")
            .IsRequired();
        builder.Ignore(p => p.Media);
        builder.Ignore(p => p.HasVariants);
        builder.Ignore(p => p.TotalStock);
        builder.Ignore(p => p.IsVisible);

        // Merchant lists and the review queue.
        builder.HasIndex(p => new { p.StoreId, p.IsArchived });
        builder.HasIndex(p => new { p.StoreId, p.Sku });
        builder.HasIndex(p => p.CategoryId);

        Children(builder.HasMany(p => p.Variants).WithOne());
        Children(builder.HasMany(p => p.Extras).WithOne());
        Children(builder.HasMany(p => p.StockMovements).WithOne());
        builder.Navigation(p => p.Variants).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(p => p.Extras).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(p => p.StockMovements).UsePropertyAccessMode(PropertyAccessMode.Field);

        // The stock never goes below zero, whatever writes the row.
        builder.ToTable(t => t.HasCheckConstraint("ck_products_base_stock", "base_stock >= 0"));
    }

    private static void Children<TChild>(ReferenceCollectionBuilder<Product, TChild> relation)
        where TChild : class =>
        relation.HasForeignKey(ProductIdProperty).OnDelete(DeleteBehavior.Cascade);
}

internal sealed class ProductVariantConfiguration : IEntityTypeConfiguration<ProductVariant>
{
    public void Configure(EntityTypeBuilder<ProductVariant> builder)
    {
        builder.ToTable("product_variants", t => t.HasCheckConstraint("ck_product_variants_stock", "stock >= 0"));
        builder.HasKey(v => v.Id);
        builder.Property(v => v.Id).ValueGeneratedNever();
        builder.Property(v => v.Color).HasMaxLength(ProductVariant.MaxOptionLength);
        builder.Property(v => v.Size).HasMaxLength(ProductVariant.MaxOptionLength);
        builder.Ignore(v => v.Label);
        builder.HasIndex(ProductConfiguration.ProductIdProperty, nameof(ProductVariant.Sku));
    }
}

internal sealed class ProductExtraConfiguration : IEntityTypeConfiguration<ProductExtra>
{
    public void Configure(EntityTypeBuilder<ProductExtra> builder)
    {
        builder.ToTable("product_extras");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();
        builder.Property(e => e.Name).IsRequired();
        builder.MapMoney(e => e.Price);
    }
}

internal sealed class StockMovementConfiguration : IEntityTypeConfiguration<StockMovement>
{
    public void Configure(EntityTypeBuilder<StockMovement> builder)
    {
        builder.ToTable("stock_movements");
        builder.HasKey(m => m.Id);
        builder.Property(m => m.Id).ValueGeneratedNever();
        builder.Property(m => m.Source).HasConversion<string>().HasMaxLength(20);
        builder.Property(m => m.Reference).HasMaxLength(StockMovement.MaxReferenceLength);
        builder.HasIndex(ProductConfiguration.ProductIdProperty, nameof(StockMovement.AtUtc));
    }
}

internal sealed class ProductOfferConfiguration : IEntityTypeConfiguration<ProductOffer>
{
    public void Configure(EntityTypeBuilder<ProductOffer> builder)
    {
        builder.ToTable("product_offers", t =>
        {
            t.HasCheckConstraint("ck_product_offers_period", "ends_at_utc > starts_at_utc");
            t.HasCheckConstraint("ck_product_offers_value", "value > 0");
        });
        builder.HasKey(o => o.Id);
        builder.Property(o => o.Id).ValueGeneratedNever();
        builder.HasOne<Product>().WithMany().HasForeignKey(o => o.ProductId).OnDelete(DeleteBehavior.Cascade);
        builder.Property(o => o.Kind).HasConversion<string>().HasMaxLength(20);
        builder.MapApproval(o => o.Approval);
        builder.Ignore(o => o.IsOpen);

        // The offers section: running offers by end date.
        builder.HasIndex(o => new { o.ProductId, o.IsCancelled });
        builder.HasIndex(o => new { o.EndsAtUtc, o.StartsAtUtc });
    }
}

/// <summary>Database names of the Listings unique indexes.</summary>
public static class ListingsConstraints
{
    public const string UniqueCategorySlug = "ux_product_categories_slug";
}
