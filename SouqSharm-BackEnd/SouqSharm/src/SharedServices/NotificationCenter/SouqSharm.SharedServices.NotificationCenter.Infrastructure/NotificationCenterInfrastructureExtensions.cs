using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SouqSharm.SharedKernel.Infrastructure.Persistence;
using SouqSharm.SharedServices.Contracts.Notifications;
using SouqSharm.SharedServices.NotificationCenter.Application.Abstractions;
using SouqSharm.SharedServices.NotificationCenter.Application.Sending;
using SouqSharm.SharedServices.NotificationCenter.Infrastructure.Persistence;
using SouqSharm.SharedServices.NotificationCenter.Infrastructure.Repositories;
using SouqSharm.SharedServices.NotificationCenter.Infrastructure.Sending;

namespace SouqSharm.SharedServices.NotificationCenter.Infrastructure;

public static class NotificationCenterInfrastructureExtensions
{
    /// <summary>Persistence (schema "notifications"), repositories, the outbox queue, dispatcher and clean-up.</summary>
    public static IServiceCollection AddNotificationCenterInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddModuleDbContext<NotificationCenterDbContext>(configuration, NotificationCenterDbContext.SchemaName);
        return services.AddNotificationCenterServices();
    }

    /// <summary>Same, with an explicit connection string (tests, tools). No background services.</summary>
    public static IServiceCollection AddNotificationCenterPersistence(this IServiceCollection services, string connectionString)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddModuleDbContext<NotificationCenterDbContext>(connectionString, NotificationCenterDbContext.SchemaName);
        services.AddScoped<INotificationCenterUnitOfWork>(sp => sp.GetRequiredService<NotificationCenterDbContext>());
        services.AddScoped<INotificationRepository, NotificationRepository>();
        services.AddScoped<IOutboxRepository, OutboxRepository>();
        services.AddSingleton<OutboxSignal>();
        services.AddSingleton<IOutboxSignal>(sp => sp.GetRequiredService<OutboxSignal>());
        return services;
    }

    private static IServiceCollection AddNotificationCenterServices(this IServiceCollection services)
    {
        services.AddScoped<INotificationCenterUnitOfWork>(sp => sp.GetRequiredService<NotificationCenterDbContext>());
        services.AddScoped<INotificationRepository, NotificationRepository>();
        services.AddScoped<IOutboxRepository, OutboxRepository>();
        services.AddSingleton<OutboxSignal>();
        services.AddSingleton<IOutboxSignal>(sp => sp.GetRequiredService<OutboxSignal>());
        services.AddScoped<IOutgoingMessageQueue, OutboxMessageQueue>();
        services.AddHostedService<OutboxDispatcher>();
        services.AddHostedService<NotificationCleanup>();
        return services;
    }
}
