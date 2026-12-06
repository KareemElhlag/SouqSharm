using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SouqSharm.Api.Shared.Modules;
using SouqSharm.Bookables.Infrastructure;

namespace SouqSharm.Bookables.Api;

/// <summary>
/// Bookables: activities, courses and services with team approval, their categories, the public catalog and booking
/// requests followed by the team on WhatsApp. Needs Identity, Stores, Storage and the notification center.
/// Settings: "Bookables" section. Details: docs/build/20-bookables.md.
/// </summary>
public sealed class BookablesModule : IModule
{
    public string Name => "Bookables";

    public void AddServices(IServiceCollection services, IConfiguration configuration) =>
        services.AddBookablesModule(configuration);
}
