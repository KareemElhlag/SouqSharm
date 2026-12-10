using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SouqSharm.Api.Shared.Modules;
using SouqSharm.Api.Shared.Validation;
using SouqSharm.SharedServices.Storage.Application.Uploads;
using SouqSharm.SharedServices.Storage.Application.Validation;
using SouqSharm.SharedKernel.Infrastructure.Messaging;
using SouqSharm.SharedServices.Contracts.Storage;
using SouqSharm.SharedServices.Storage.Application;
using SouqSharm.SharedServices.Storage.Infrastructure;

namespace SouqSharm.SharedServices.Storage.Api;

/// <summary>
/// The shared object storage. Modules depend only on <see cref="IStoredObjects"/> and <see cref="IObjectStorage"/>
/// (SharedServices.Contracts). Settings: "Storage" section. Details: docs/build/17-object-storage.md.
/// </summary>
public sealed class StorageModule : IModule
{
    public string Name => "Storage";

    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        var settings = new StorageSettings();
        configuration.GetSection(StorageSettings.SectionName).Bind(settings);
        services.AddStorageInfrastructure(configuration, settings);
        services.AddHandlersFromAssembly(typeof(StorageSettings).Assembly);
        services.AddMessageValidator<UploadFileCommand, UploadFileCommandValidator>();
    }
}
