using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SouqSharm.Api.Shared.Modules;
using SouqSharm.Stores.Infrastructure;

namespace SouqSharm.Stores.Api;

/// <summary>
/// Stores: the store aggregate, its owner link, profile and photos with team approval, categories and settings.
/// Needs Identity (accounts), Listings (IStoreListings) and Storage (IStoredObjects). Details: docs/build/18-marketplace-endpoints.md.
/// </summary>
public sealed class StoresModule : IModule
{
    public string Name => "Stores";

    public void AddServices(IServiceCollection services, IConfiguration configuration) =>
        services.AddStoresModule(configuration);
}
