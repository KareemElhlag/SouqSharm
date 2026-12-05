using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SouqSharm.SharedKernel.Infrastructure.Persistence;
using SouqSharm.SharedServices.Contracts.Providers;
using SouqSharm.SharedServices.Contracts.Storage;
using SouqSharm.SharedServices.Storage.Application;
using SouqSharm.SharedServices.Storage.Application.Abstractions;
using SouqSharm.SharedServices.Storage.Application.Uploads;
using SouqSharm.SharedServices.Storage.Infrastructure.Local;
using SouqSharm.SharedServices.Storage.Infrastructure.Persistence;

namespace SouqSharm.SharedServices.Storage.Infrastructure;

public static class StorageInfrastructureExtensions
{
    /// <summary>
    /// The object storage: schema "storage", the "local" provider (Providers:ObjectStorage:Default, default "local"),
    /// signed read links, <see cref="IStoredObjects"/> for the modules, and the clean-up job.
    /// </summary>
    public static IServiceCollection AddStorageInfrastructure(this IServiceCollection services, IConfiguration configuration, StorageSettings settings)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(settings);
        settings.Validate();

        services.AddSingleton(settings);
        services.AddModuleDbContext<StorageDbContext>(configuration, StorageDbContext.SchemaName);
        services.AddScoped<IStorageUnitOfWork>(sp => sp.GetRequiredService<StorageDbContext>());
        services.AddScoped<IStoredObjectRepository, StoredObjectRepository>();
        services.AddSingleton<IObjectLinkSigner, HmacObjectLinkSigner>();
        services.AddProvider<IObjectStorage, LocalObjectStorage>();
        services.AddScoped<IStoredObjects, StoredObjects>();
        services.AddHostedService<StorageCleanup>();
        return services;
    }
}
