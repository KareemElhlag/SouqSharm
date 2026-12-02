using Microsoft.EntityFrameworkCore;
using SouqSharm.Listings.Application.Abstractions;
using SouqSharm.Listings.Domain.Offers;
using SouqSharm.Listings.Domain.Products;
using SouqSharm.SharedKernel.Infrastructure.Persistence;

namespace SouqSharm.Listings.Infrastructure.Persistence;

/// <summary>Listings tables in schema "listings": products and their children, categories, offers.</summary>
public sealed class ListingsDbContext(DbContextOptions<ListingsDbContext> options) : ModuleDbContext(options), IListingsUnitOfWork
{
    public const string SchemaName = "listings";

    public DbSet<Product> Products => Set<Product>();

    public DbSet<ProductOffer> Offers => Set<ProductOffer>();

    protected override string Schema => SchemaName;

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        base.ConfigureConventions(configurationBuilder);

        configurationBuilder.Properties<ProductId>().HaveConversion<ProductIdConverter>();
        configurationBuilder.Properties<ProductCategoryId>().HaveConversion<ProductCategoryIdConverter>();
        configurationBuilder.Properties<ProductOfferId>().HaveConversion<ProductOfferIdConverter>();
        configurationBuilder.Properties<Barcode>().HaveConversion<BarcodeConverter>().HaveMaxLength(14);
        configurationBuilder.Properties<Sku>().HaveConversion<SkuConverter>().HaveMaxLength(Sku.MaxLength);
        configurationBuilder.Properties<ProductContent>().HaveConversion<ProductContentConverter>().HaveColumnType("jsonb");
    }
}
