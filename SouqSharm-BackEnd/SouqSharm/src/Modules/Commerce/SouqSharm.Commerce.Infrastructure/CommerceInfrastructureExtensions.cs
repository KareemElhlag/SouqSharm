using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SouqSharm.Commerce.Application.Abstractions;
using SouqSharm.Commerce.Infrastructure.Persistence;
using SouqSharm.Commerce.Infrastructure.Repositories;
using SouqSharm.Commerce.Infrastructure.Services;
using SouqSharm.SharedKernel.Infrastructure.Messaging;
using SouqSharm.SharedKernel.Infrastructure.Persistence;
using SouqSharm.SharedServices.Contracts.ExchangeRates;

namespace SouqSharm.Commerce.Infrastructure;

public static class CommerceInfrastructureExtensions
{
    /// <summary>
    /// The Commerce module: DbContext (schema commerce), repositories, order numbers, settings, the expiry job and
    /// handlers. Needs the Identity, Stores and Listings contracts. An exchange-rate provider registered before this
    /// call replaces the "no estimate" default.
    /// </summary>
    public static IServiceCollection AddCommerceModule(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddModuleDbContext<CommerceDbContext>(configuration, CommerceDbContext.SchemaName);
        services.AddScoped<ICommerceUnitOfWork>(sp => sp.GetRequiredService<CommerceDbContext>());

        services.AddScoped<ICartRepository, CartRepository>();
        services.AddScoped<IOrderRequestRepository, OrderRequestRepository>();
        services.AddScoped<IOrderNumberSequence, OrderNumberSequence>();
        services.AddScoped<IOrderQueries, OrderQueries>();
        services.AddSingleton<ICommerceSettings, ConfigurationCommerceSettings>();
        services.TryAddSingleton<IExchangeRates, NoExchangeRates>();
        services.AddHostedService<OrderExpiryJob>();
        services.AddHandlersFromAssembly(typeof(ICommerceUnitOfWork).Assembly);
        return services;
    }
}
