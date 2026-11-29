using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SouqSharm.SharedServices.Contracts.Notifications;
using SouqSharm.SharedServices.Contracts.Providers;
using SouqSharm.SharedKernel.Errors;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.SharedServices.Notifications.Queue;

/// <summary>
/// Sends queued messages through the default email/SMS provider, 3 attempts with growing delay.
/// Email is required (resolved at startup: no provider stops the application instead of losing codes).
/// SMS is optional for now (phone verification is postponed): an SMS without a provider is logged and dropped.
/// Logs never contain the message text (it can hold codes) and mask the recipient.
/// </summary>
internal sealed partial class OutgoingMessageDispatcher(
    ChannelOutgoingMessageQueue queue,
    IProviderRegistry<IEmailSender> emailSenders,
    IServiceProvider services,
    ILogger<OutgoingMessageDispatcher> logger) : BackgroundService
{
    private static readonly TimeSpan[] RetryDelays = [TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(10)];

    public override Task StartAsync(CancellationToken cancellationToken)
    {
        // Fail fast on configuration errors.
        _ = emailSenders.Default;
        return base.StartAsync(cancellationToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var message in queue.Reader.ReadAllAsync(stoppingToken))
        {
            await SendWithRetriesAsync(message, stoppingToken);
        }
    }

    private async Task SendWithRetriesAsync(OutgoingMessage message, CancellationToken stoppingToken)
    {
        var recipient = Mask(message.Email?.To ?? message.Sms?.To ?? string.Empty);
        var channel = message.Email is not null ? "email" : "sms";

        for (var attempt = 0; ; attempt++)
        {
            var smsSenders = message.Sms is null ? null : services.GetService<IEnumerable<ISmsSender>>()?.Any() == true
                ? services.GetRequiredService<IProviderRegistry<ISmsSender>>()
                : null;
            if (message.Sms is not null && smsSenders is null)
            {
                LogGaveUp(logger, channel, recipient, "NoSmsProvider");
                return;
            }

            Result result;
            try
            {
                result = message.Email is not null
                    ? await emailSenders.Default.SendAsync(message.Email, stoppingToken)
                    : await smsSenders!.Default.SendAsync(message.Sms!, stoppingToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                LogSendException(logger, exception, channel, recipient, attempt + 1);
                result = Result.Failure(new Error(SharedKernelErrorCodes.General.Unexpected));
            }

            if (result.IsSuccess)
            {
                return;
            }

            if (attempt >= RetryDelays.Length)
            {
                LogGaveUp(logger, channel, recipient, result.Error.Code);
                return;
            }

            await Task.Delay(RetryDelays[attempt], stoppingToken);
        }
    }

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

    [LoggerMessage(Level = LogLevel.Warning, Message = "Sending {Channel} to {Recipient} failed (attempt {Attempt}).")]
    private static partial void LogSendException(ILogger logger, Exception exception, string channel, string recipient, int attempt);

    [LoggerMessage(Level = LogLevel.Error, Message = "Giving up sending {Channel} to {Recipient}: {ErrorCode}.")]
    private static partial void LogGaveUp(ILogger logger, string channel, string recipient, string errorCode);
}
