using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SouqSharm.SharedServices.Contracts.Notifications;
using SouqSharm.SharedServices.NotificationCenter.Application.Realtime;
using StackExchange.Redis;

namespace SouqSharm.SharedServices.NotificationCenter.Api.Realtime;

/// <summary>
/// Cuts live hub connections of a revoked session (ADR-0015). Locally it aborts the connections this
/// instance holds, through <see cref="SessionConnectionRegistry"/>. Across instances it cannot use the
/// SignalR backplane: <c>IHubContext</c> can only <i>send</i> through it, and a client method asking the
/// client to disconnect is not enforcement (a hostile client ignores it and keeps receiving
/// <c>Clients.User</c> pushes). So when the Redis backplane is configured, the revoked session id is also
/// published on our own Redis pub/sub channel — same Redis, same channel prefix — and every instance
/// aborts its local matches on receipt (the publisher receives its own message too; aborting twice is a
/// no-op). Without Redis there is one instance by definition and the local abort is the whole job.
/// A publish failure throws, so the domain-event outbox retries the <c>SessionRevoked</c> event instead of
/// silently leaving other instances connected; the local abort has already happened by then.
/// </summary>
public sealed partial class SignalRSessionDisconnector(
    SessionConnectionRegistry registry,
    RealtimeSettings settings,
    ILogger<SignalRSessionDisconnector> logger)
    : IRealtimeSessionDisconnector, IHostedService, IAsyncDisposable
{
    private readonly SemaphoreSlim _redisGate = new(1, 1);
    private ConnectionMultiplexer? _redis;
    private bool _subscribed;

    private RedisChannel Channel => RedisChannel.Literal($"{settings.RedisChannelPrefix}:session-revoked");

    public async Task DisconnectSessionAsync(Guid sessionId, CancellationToken cancellationToken = default)
    {
        var aborted = registry.DisconnectSession(sessionId);
        LogDisconnected(logger, sessionId, aborted);

        if (!settings.UseRedisBackplane)
        {
            return;
        }

        var redis = await EnsureRedisAsync(cancellationToken).ConfigureAwait(false);
        await redis.GetSubscriber()
            .PublishAsync(Channel, sessionId.ToString("D"))
            .WaitAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (settings.UseRedisBackplane)
        {
            // Subscribe before traffic: a revoke published by another instance must reach this one even
            // if this instance never publishes one itself. AbortOnConnectFail is off (see EnsureRedis),
            // so a Redis that is down at startup reconnects in the background instead of failing the host.
            _ = await EnsureRedisAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        if (_redis is { } redis)
        {
            await redis.GetSubscriber().UnsubscribeAsync(Channel).ConfigureAwait(false);
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_redis is { } redis)
        {
            await redis.DisposeAsync().ConfigureAwait(false);
            _redis = null;
        }

        _redisGate.Dispose();
    }

    private async Task<ConnectionMultiplexer> EnsureRedisAsync(CancellationToken cancellationToken)
    {
        if (_redis is { } existing && _subscribed)
        {
            return existing;
        }

        await _redisGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_redis is null)
            {
                var options = ConfigurationOptions.Parse(settings.RedisConnectionString);
                options.AbortOnConnectFail = false;
                _redis = await ConnectionMultiplexer.ConnectAsync(options).ConfigureAwait(false);
            }

            if (!_subscribed)
            {
                await _redis.GetSubscriber()
                    .SubscribeAsync(Channel, OnSessionRevokedMessage)
                    .ConfigureAwait(false);
                _subscribed = true;
            }

            return _redis;
        }
        finally
        {
            _redisGate.Release();
        }
    }

    private void OnSessionRevokedMessage(RedisChannel channel, RedisValue message)
    {
        // Only a session id ever rides this channel; anything else is ignored, never trusted.
        if (Guid.TryParse(message.ToString(), out var sessionId))
        {
            var aborted = registry.DisconnectSession(sessionId);
            LogDisconnected(logger, sessionId, aborted);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Session {SessionId} revoked: aborted {AbortedCount} live realtime connection(s) on this instance.")]
    private static partial void LogDisconnected(ILogger logger, Guid sessionId, int abortedCount);
}
