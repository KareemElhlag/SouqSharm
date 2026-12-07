using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SouqSharm.Listings.Application.Abstractions;
using SouqSharm.Listings.Application.Catalog;
using SouqSharm.Listings.Application.Offers;
using SouqSharm.Listings.Contracts;
using SouqSharm.Listings.Domain.Errors;
using SouqSharm.Listings.Infrastructure.Persistence;
using SouqSharm.Listings.Infrastructure.Persistence.Configurations;
using SouqSharm.Listings.Infrastructure.Repositories;
using SouqSharm.SharedKernel.Infrastructure;
using SouqSharm.SharedKernel.Infrastructure.Messaging;
using SouqSharm.SharedKernel.Infrastructure.Persistence;
using SouqSharm.SharedKernel.Primitives;

namespace SouqSharm.Listings.Infrastructure;

public static class ListingsInfrastructureExtensions
{
    /// <summary>
    /// Everything the Listings module needs: DbContext (schema listings), repositories, read queries, handlers, offer
    /// pricing and the contracts for other modules (catalog quotes, stock reservations, product directory).
    /// Needs <c>IStoreDirectory</c> from the Stores module. Inventory integrations register <see cref="IInventorySource"/>.
    /// </summary>
    public static IServiceCollection AddListingsModule(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddModuleDbContext<ListingsDbContext>(configuration, ListingsDbContext.SchemaName);
        services.AddScoped<IListingsUnitOfWork>(sp => sp.GetRequiredService<ListingsDbContext>());
        services.AddUniqueConstraintError(ListingsConstraints.UniqueCategorySlug, ListingErrors.CategorySlugInvalid.ForField("slug"));

        services.AddScoped<IProductRepository, ProductRepository>();
        services.AddScoped<IProductCategoryRepository, ProductCategoryRepository>();
        services.AddScoped<IProductOfferRepository, ProductOfferRepository>();
        services.AddScoped<IProductQueries, ProductQueries>();
        services.AddScoped<IOfferQueries, OfferQueries>();
        services.AddScoped<IListingStatistics, ListingStatistics>();
        services.AddScoped<IProductPricing, OfferPricing>();

        services.TryAddSingleton<ISupportedLanguages>(SupportedLanguages.Default);
        services.AddScoped<IListingCatalog, ListingCatalog>();
        services.AddScoped<IStockReservations, StockReservations>();
        services.AddScoped<IProductDirectory, ProductDirectory>();
        services.AddScoped<IStoreListings, StoreListings>();
        services.AddHandlersFromAssembly(typeof(ListingCatalog).Assembly);
        return services;
    }
}
