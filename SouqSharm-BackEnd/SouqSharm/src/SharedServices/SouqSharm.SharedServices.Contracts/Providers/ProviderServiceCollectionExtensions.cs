using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace SouqSharm.SharedServices.Contracts.Providers;

public static class ProviderServiceCollectionExtensions
{
    /// <summary>
    /// Registers one implementation of a provider contract and (once) its registry.
    /// The default provider is read from configuration: <c>Providers:{Contract}:Default</c>
    /// (e.g. "Providers:FileStorage:Default": "local").
    /// </summary>
    public static IServiceCollection AddProvider<TContract, TImplementation>(this IServiceCollection services)
        where TContract : class, IProvider
        where TImplementation : class, TContract
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddSingleton<TImplementation>();
        services.AddSingleton<TContract>(sp => sp.GetRequiredService<TImplementation>());
        services.TryAddSingleton<IProviderRegistry<TContract>>(sp => new ProviderRegistry<TContract>(
            sp.GetServices<TContract>(),
            sp.GetService<IConfiguration>()?[DefaultProviderKey<TContract>()]));

        return services;
    }

    /// <summary>"IFileStorage" → "Providers:FileStorage:Default".</summary>
    public static string DefaultProviderKey<TContract>()
    {
        var name = typeof(TContract).Name;
        if (name.Length > 1 && name[0] == 'I' && char.IsUpper(name[1]))
        {
            name = name[1..];
        }

        return $"Providers:{name}:Default";
    }
}
