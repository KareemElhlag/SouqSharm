using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SouqSharm.Api.Shared.Modules;
using SouqSharm.Api.Shared.Security;
using SouqSharm.SharedKernel.Infrastructure.Messaging;
using SouqSharm.SharedServices.Contracts.Notifications;
using SouqSharm.SharedServices.NotificationCenter.Application.Sending;
using SouqSharm.SharedServices.NotificationCenter.Api.Realtime;
using SouqSharm.SharedServices.NotificationCenter.Application.Templates;
using SouqSharm.SharedServices.NotificationCenter.Infrastructure;

namespace SouqSharm.SharedServices.NotificationCenter.Api;

/// <summary>
/// The shared notification engine. Modules depend only on <see cref="INotificationService"/> and
/// <see cref="IOutgoingMessageQueue"/> (SharedServices.Contracts); the owner of accounts registers an
/// <see cref="INotificationRecipientDirectory"/>. Templates: every <c>*.notifications.json</c> in the app folder,
/// checked at startup. Saved in-app notifications are also pushed live over the SignalR hub
/// (<see cref="NotificationsHub"/>); the inbox stays the record. Details: docs/build/10-notifications.md.
/// </summary>
public sealed class NotificationCenterModule : IModule
{
    public string Name => "NotificationCenter";

    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        var settings = new OutboxSettings();
        configuration.GetSection(OutboxSettings.SectionName).Bind(settings);
        settings.Validate();
        services.AddSingleton(settings);

        services.AddSingleton(TemplateCatalog.LoadFrom(AppContext.BaseDirectory));
        services.AddNotificationCenterInfrastructure(configuration);
        services.AddScoped<INotificationService, NotificationService>();
        services.AddHandlersFromAssembly(typeof(NotificationService).Assembly);
        services.AddNotificationRealtime(configuration);
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        endpoints.MapHub<NotificationsHub>(HubAccessToken.NotificationsHubPath);
    }
}
