using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SouqSharm.Api.Shared.Modules;
using SouqSharm.Listings.Infrastructure;

namespace SouqSharm.Listings.Api;

/// <summary>
/// Listings: products (variants, extras, photos, stock), offers and product categories, with team approval.
/// Needs Stores (IStoreDirectory) and Storage (IStoredObjects). Details: docs/build/18-marketplace-endpoints.md.
/// </summary>
public sealed class ListingsModule : IModule
{
    public string Name => "Listings";

    public void AddServices(IServiceCollection services, IConfiguration configuration) =>
        services.AddListingsModule(configuration);
}
