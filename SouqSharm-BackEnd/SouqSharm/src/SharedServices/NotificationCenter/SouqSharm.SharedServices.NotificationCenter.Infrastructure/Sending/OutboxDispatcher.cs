using System.Diagnostics;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Observability;
using SouqSharm.SharedKernel.Results;
using SouqSharm.SharedServices.Contracts.Notifications;
using SouqSharm.SharedServices.Contracts.Providers;
using SouqSharm.SharedServices.NotificationCenter.Application.Sending;
using SouqSharm.SharedServices.NotificationCenter.Domain.Outbox;
using SouqSharm.SharedServices.NotificationCenter.Infrastructure.Persistence;
using SouqSharm.SharedServices.NotificationCenter.Infrastructure.Persistence.Configurations;

namespace SouqSharm.SharedServices.NotificationCenter.Infrastructure.Sending;

/// <summary>
/// Sends due outbox messages. Each round claims a batch with <c>FOR UPDATE SKIP LOCKED</c> (several API instances never
/// send the same message), sends each message on its own (one failing provider call does not hold the others back),
/// and records the result on the row. Delivery is at-least-once: a crash between sending and saving can repeat a send.
/// An email provider must be registered: the host refuses to start without one.
/// </summary>
internal sealed partial class OutboxDispatcher(
    IServiceScopeFactory scopes,
    OutboxSignal signal,
    OutboxSettings settings,
    IProviderRegistry<IEmailSender> emailProviders,
    ILogger<OutboxDispatcher> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        LogStarted(logger, emailProviders.Default.Name);
        while (!stoppingToken.IsCancellationRequested)
        {
            var claimed = 0;
            try
            {
                claimed = await DispatchBatchAsync(stoppingToken).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                LogRoundFailed(logger, exception);
            }

            if (claimed < settings.BatchSize)
            {
                await signal.WaitAsync(TimeSpan.FromSeconds(settings.PollSeconds), stoppingToken).ConfigureAwait(false);
            }
        }
    }

    /// <summary>One round; returns how many messages were claimed (a full batch means: go again at once).</summary>
    internal async Task<int> DispatchBatchAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var db = services.GetRequiredService<NotificationCenterDbContext>();
        var clock = services.GetRequiredService<IClock>();

        return await db.ExecuteInTransactionAsync(
            async ct =>
            {
                var now = clock.UtcNow;
                var ids = await db.Database
                    .SqlQuery<Guid>($"""
                        SELECT id AS "Value" FROM notifications.outbox_messages
                        WHERE status = 'Pending' AND next_attempt_at_utc <= {now}
                        ORDER BY next_attempt_at_utc
                        LIMIT {settings.BatchSize}
                        FOR UPDATE SKIP LOCKED
                        """)
                    .ToListAsync(ct)
                    .ConfigureAwait(false);
                if (ids.Count == 0)
                {
                    return 0;
                }

                var messages = await db.OutboxMessages.Where(m => ids.Contains(m.Id)).ToListAsync(ct).ConfigureAwait(false);
                foreach (var message in messages)
                {
                    await SendAsync(services, message, now, ct).ConfigureAwait(false);
                }

                await db.SaveChangesAsync(ct).ConfigureAwait(false);
                return messages.Count;
            },

            // Sending is a side effect: never re-run this batch on a conflict (the claimed rows are locked anyway).
            new TransactionOptions { RetryOnConflict = false },
            cancellationToken).ConfigureAwait(false);
    }

    private async Task SendAsync(IServiceProvider services, OutboxMessage message, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var recipient = Mask(message.Recipient);
        if (message.IsExpired(now))
        {
            message.Expire(now);
            LogExpired(logger, message.Channel, recipient);
            return;
        }

        string? providerName = null;
        Result result;
        var outcome = "failure";
        var started = Stopwatch.GetTimestamp();
        using var activity = SouqTelemetry.ActivitySource.StartActivity("outbox.send", ActivityKind.Client);
        activity?.SetTag("souqsharm.channel", message.Channel.ToString());
        activity?.SetTag("souqsharm.attempt", message.Attempts + 1);
        try
        {
            switch (message.Channel)
            {
                case DeliveryChannel.Email:
                    {
                        var provider = emailProviders.Default;
                        providerName = provider.Name;
                        result = await provider.SendAsync(Read<EmailMessage>(message), cancellationToken).ConfigureAwait(false);
                        break;
                    }

                case DeliveryChannel.Sms:
                    {
                        var registry = services.GetService<IProviderRegistry<ISmsSender>>();
                        if (registry is null)
                        {
                            result = Result.Failure(new Error("NTF.Provider.NotConfigured"));
                            break;
                        }

                        providerName = registry.Default.Name;
                        result = await registry.Default.SendAsync(Read<SmsMessage>(message), cancellationToken).ConfigureAwait(false);
                        break;
                    }

                default:
                    result = Result.Failure(new Error("NTF.Channel.Unsupported"));
                    break;
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogSendException(logger, exception, message.Channel, recipient, message.Attempts + 1);
            result = Result.Failure(new Error(exception.GetType().Name));
            outcome = "exception";
        }

        // Provider log: one metric point per call (provider, channel, outcome, duration).
        outcome = result.IsSuccess ? "success" : outcome;
        var tags = new TagList
        {
            { "provider", providerName ?? "none" },
            { "channel", message.Channel.ToString() },
            { "outcome", outcome },
        };
        SouqTelemetry.ProviderCalls.Add(1, tags);
        SouqTelemetry.ProviderCallDuration.Record(Stopwatch.GetElapsedTime(started).TotalMilliseconds, tags);
        activity?.SetTag("souqsharm.provider", providerName);
        activity?.SetStatus(result.IsSuccess ? ActivityStatusCode.Ok : ActivityStatusCode.Error, result.IsSuccess ? null : result.Error.Code);

        if (result.IsSuccess)
        {
            message.MarkSent(providerName ?? "unknown", now);
            LogSent(logger, message.Channel, recipient, providerName ?? "unknown", message.Attempts);
            return;
        }

        message.MarkFailed(providerName, result.Error.Code, now, settings.MaxAttempts, settings.RetryDelays);
        if (message.Status == OutboxStatus.Dead)
        {
            LogDead(logger, message.Channel, recipient, result.Error.Code, message.Attempts);
        }
        else
        {
            LogRetry(logger, message.Channel, recipient, result.Error.Code, message.Attempts, message.NextAttemptAtUtc);
        }
    }

    private static T Read<T>(OutboxMessage message) =>
        JsonSerializer.Deserialize<T>(message.Payload) ?? throw new InvalidOperationException($"Outbox message {message.Id} has no {typeof(T).Name}.");

    /// <summary>"mona.hassan@example.com" → "mo***@example.com"; "+201001234567" → "+2010*****567".</summary>
    internal static string Mask(string recipient)
    {
        var at = recipient.IndexOf('@', StringComparison.Ordinal);
        if (at > 0)
        {
            return recipient[..Math.Min(2, at)] + "***" + recipient[at..];
        }

        return recipient.Length > 8 ? recipient[..5] + new string('*', recipient.Length - 8) + recipient[^3..] : "***";
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Outbox dispatcher started (email provider {Provider}).")]
    private static partial void LogStarted(ILogger logger, string provider);

    [LoggerMessage(Level = LogLevel.Error, Message = "Outbox round failed; retrying on the next round.")]
    private static partial void LogRoundFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Information, Message = "Sent {Channel} to {Recipient} via {Provider} (attempt {Attempt}).")]
    private static partial void LogSent(ILogger logger, DeliveryChannel channel, string recipient, string provider, int attempt);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Sending {Channel} to {Recipient} threw (attempt {Attempt}).")]
    private static partial void LogSendException(ILogger logger, Exception exception, DeliveryChannel channel, string recipient, int attempt);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Sending {Channel} to {Recipient} failed with {ErrorCode} (attempt {Attempt}); next try at {NextAttempt}.")]
    private static partial void LogRetry(ILogger logger, DeliveryChannel channel, string recipient, string errorCode, int attempt, DateTimeOffset nextAttempt);

    [LoggerMessage(Level = LogLevel.Error, Message = "Gave up sending {Channel} to {Recipient}: {ErrorCode} after {Attempts} attempt(s).")]
    private static partial void LogDead(ILogger logger, DeliveryChannel channel, string recipient, string errorCode, int attempts);

    [LoggerMessage(Level = LogLevel.Information, Message = "{Channel} to {Recipient} expired before it could be sent.")]
    private static partial void LogExpired(ILogger logger, DeliveryChannel channel, string recipient);
}
