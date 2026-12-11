using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SouqSharm.SharedServices.Contracts.Notifications;
using SouqSharm.SharedServices.NotificationCenter.Application.Abstractions;
using SouqSharm.SharedServices.NotificationCenter.Application.Realtime;
using StackExchange.Redis;

namespace SouqSharm.SharedServices.NotificationCenter.Api.Realtime;

/// <summary>
/// <c>Notifications:Realtime</c> settings. The Redis connection string is the scale-out switch: empty (the
/// tracked default) means one API instance serves every connection itself; set it — through the environment
/// (<c>Notifications__Realtime__RedisConnectionString</c>) or a secret store, never a tracked file — and every
/// instance must set the same value, so a push on one instance reaches connections held by the others.
/// </summary>
public sealed class RealtimeSettings
{
    public const string SectionName = "Notifications:Realtime";

    /// <summary>Empty = no backplane (single instance). Non-empty = Redis backplane for several instances.</summary>
    public string RedisConnectionString { get; set; } = string.Empty;

    /// <summary>Redis channel prefix; keep it distinct per environment sharing one Redis.</summary>
    public string RedisChannelPrefix { get; set; } = "souqsharm-signalr";

    public bool UseRedisBackplane => !string.IsNullOrWhiteSpace(RedisConnectionString);

    public void Validate()
    {
        if (UseRedisBackplane && string.IsNullOrWhiteSpace(RedisChannelPrefix))
        {
            throw new InvalidOperationException(
                $"{SectionName}:RedisChannelPrefix must not be empty when a Redis backplane is configured.");
        }
    }
}

public static class RealtimeRegistration
{
    /// <summary>
    /// SignalR for the notifications hub: identity from the JWT <c>sub</c> claim, small receive limit (the hub
    /// has no client methods, so a client only ever sends pings), and the optional Redis backplane.
    /// </summary>
    public static IServiceCollection AddNotificationRealtime(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        var settings = new RealtimeSettings();
        configuration.GetSection(RealtimeSettings.SectionName).Bind(settings);
        settings.Validate();
        services.AddSingleton(settings);

        services.AddSingleton<IUserIdProvider, SubClaimUserIdProvider>();
        services.AddSingleton<IRealtimeNotificationPusher, SignalRNotificationPusher>();

        // Cutting live connections on session revoke: the hub registers each connection under its sid,
        // Identity's SessionRevoked consumer calls the disconnector, and with a Redis backplane the
        // disconnector also fans the revoke out to the other instances (see SignalRSessionDisconnector).
        services.AddSingleton<SessionConnectionRegistry>();
        services.AddSingleton<SignalRSessionDisconnector>();
        services.AddSingleton<IRealtimeSessionDisconnector>(
            services => services.GetRequiredService<SignalRSessionDisconnector>());
        services.AddHostedService(
            services => services.GetRequiredService<SignalRSessionDisconnector>());

        var signalR = services.AddSignalR(options =>
        {
            // Server-to-client only: nothing legitimate is large. 32 KB caps a hostile/buggy client.
            options.MaximumReceiveMessageSize = 32 * 1024;
            options.MaximumParallelInvocationsPerClient = 1;
            options.EnableDetailedErrors = false;
        });

        if (settings.UseRedisBackplane)
        {
            signalR.AddStackExchangeRedis(settings.RedisConnectionString, options =>
            {
                options.Configuration.ChannelPrefix = RedisChannel.Literal(settings.RedisChannelPrefix);
            });
        }

        return services;
    }
}
