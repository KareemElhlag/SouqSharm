using Microsoft.Extensions.DependencyInjection.Extensions;
using SouqSharm.Api.Shared.Modules;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Infrastructure.Events;
using SouqSharm.SharedKernel.Infrastructure.Integrations;
using SouqSharm.SharedKernel.Infrastructure.Persistence;
using SouqSharm.SharedKernel.Infrastructure.Settings;
using SouqSharm.SharedKernel.Primitives;

namespace SouqSharm.Api.Platform;

/// <summary>
/// Team platform endpoints that compose the modules: runtime settings (schema "platform", read through an in-memory
/// cache) and the team/merchant dashboard summaries.
/// </summary>
internal sealed class PlatformAdminModule : IModule
{
    public string Name => "Platform";

    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddModuleDbContext<PlatformSettingsDbContext>(configuration, PlatformSettingsDbContext.SchemaName);
        services.AddScoped<PlatformSettingsStore>();
        services.AddScoped<PlatformSettingsService>();
        services.AddSingleton<PlatformSettingsCache>();
        services.Replace(ServiceDescriptor.Singleton<IPlatformSettingsOverrides>(sp => sp.GetRequiredService<PlatformSettingsCache>()));
        services.AddHostedService<PlatformSettingsRefresher>();

        // Integration foundation (inbox/outbox on schema "platform"); no live integration registers a handler or sender.
        services.AddIntegrationFoundation();
        services.AddHostedService<IntegrationOutboxWorker>();

        // Transactional domain-event outbox (schema "platform"): events are stored with the work that raised them
        // and delivered to IDomainEventHandler consumers after commit by this worker.
        var domainEventOutbox = new DomainEventOutboxSettings();
        configuration.GetSection(DomainEventOutboxSettings.SectionName).Bind(domainEventOutbox);
        services.AddDomainEventOutbox(domainEventOutbox);
        services.AddHostedService<DomainEventOutboxWorker>();
        services.AddHostedService<DomainEventOutboxCleanupWorker>();

        // Enabled languages: the runtime setting first, then Platform:Languages from appsettings.
        var configured = PlatformSettingsService.ConfiguredLanguagesFrom(configuration);
        services.Replace(ServiceDescriptor.Singleton<ISupportedLanguages>(sp => new PlatformLanguages(sp.GetRequiredService<IPlatformSettingsOverrides>(), configured)));
    }
}
