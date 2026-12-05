using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SouqSharm.Api.Shared.Modules;
using SouqSharm.Commerce.Infrastructure;

namespace SouqSharm.Commerce.Api;

/// <summary>
/// Commerce: the physical-products cart, checkout into one purchase request per store with a WhatsApp link, and
/// the request statuses. Needs Identity, Stores and Listings. Settings: "Commerce" section.
/// </summary>
public sealed class CommerceModule : IModule
{
    public string Name => "Commerce";

    public void AddServices(IServiceCollection services, IConfiguration configuration) =>
        services.AddCommerceModule(configuration);
}
