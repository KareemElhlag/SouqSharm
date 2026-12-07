using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SouqSharm.Identity.Contracts;
using SouqSharm.SharedKernel.Infrastructure;
using SouqSharm.SharedKernel.Infrastructure.Messaging;
using SouqSharm.SharedKernel.Infrastructure.Persistence;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.Stores.Application.Abstractions;
using SouqSharm.Stores.Application.Stores;
using SouqSharm.Stores.Contracts;
using SouqSharm.Stores.Domain.Errors;
using SouqSharm.Stores.Infrastructure.Persistence;
using SouqSharm.Stores.Infrastructure.Persistence.Configurations;
using SouqSharm.Stores.Infrastructure.Repositories;
using SouqSharm.Stores.Infrastructure.Services;

namespace SouqSharm.Stores.Infrastructure;

public static class StoresInfrastructureExtensions
{
    /// <summary>
    /// Everything the Stores module needs: its DbContext (schema stores), unit of work, repositories, store numbers,
    /// unique-index errors, handlers and the <see cref="IStoreDirectory"/> contract for other modules.
    /// Needs the Identity contracts (IAccountDirectory, IAccountSuspension) registered by the Identity module.
    /// </summary>
    public static IServiceCollection AddStoresModule(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddModuleDbContext<StoresDbContext>(configuration, StoresDbContext.SchemaName);
        services.AddScoped<IStoresUnitOfWork>(sp => sp.GetRequiredService<StoresDbContext>());

        services.AddUniqueConstraintError(StoresConstraints.UniqueCategorySlug, StoreErrors.CategorySlugTaken.ForField("slug"));
        services.AddUniqueConstraintError(StoresConstraints.UniqueMemberUser, StoreErrors.MerchantHasStore.ForField("userId"));
        services.AddUniqueConstraintError(StoresConstraints.UniqueStoreOwner, StoreErrors.OwnerAlreadyLinked);

        services.AddScoped<IStoreRepository, StoreRepository>();
        services.AddScoped<IStoreCategoryRepository, StoreCategoryRepository>();
        services.AddScoped<IStoreQueries, StoreQueries>();
        services.AddScoped<IStoreStatistics, StoreStatistics>();
        services.AddScoped<IStoreNumberSequence, StoreNumberSequence>();
        services.TryAddSingleton<ISupportedLanguages>(SupportedLanguages.Default);
        services.AddScoped<IStoreDirectory, StoreDirectory>();
        services.AddScoped<IStoreSellingIndex, StoreSellingIndex>();
        services.AddScoped<IOwnedStoreActions, OwnedStoreActions>();
        services.AddScoped<IHoldBlocker, StoreHoldBlocker>();
        services.AddScoped<IStoresCompensationLog, StoresCompensationLog>();
        services.AddHandlersFromAssembly(typeof(StoreDirectory).Assembly);
        return services;
    }
}
