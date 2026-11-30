using Microsoft.Extensions.Logging;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Results;
using SouqSharm.SharedServices.Contracts.Notifications;

namespace SouqSharm.SharedServices.Notifications.Development;

/// <summary>Development email "provider": writes the message to the log and the <see cref="DevelopmentMessageLog"/>.</summary>
internal sealed partial class LogEmailSender(DevelopmentMessageLog log, IClock clock, ILogger<LogEmailSender> logger) : IEmailSender
{
    public string Name => "log";

    public Task<Result> SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);
        log.Add(new SentMessage("email", message.To, message.Subject, message.PlainTextBody ?? message.HtmlBody, clock.UtcNow));
        LogEmail(logger, message.To, message.Subject, message.PlainTextBody ?? message.HtmlBody);
        return Task.FromResult(Result.Success());
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "[DEV EMAIL] To {To} — {Subject}\n{Body}")]
    private static partial void LogEmail(ILogger logger, string to, string subject, string body);
}

/// <summary>Development SMS "provider": writes the message to the log and the <see cref="DevelopmentMessageLog"/>.</summary>
internal sealed partial class LogSmsSender(DevelopmentMessageLog log, IClock clock, ILogger<LogSmsSender> logger) : ISmsSender
{
    public string Name => "log";

    public Task<Result> SendAsync(SmsMessage message, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);
        log.Add(new SentMessage("sms", message.To, null, message.Text, clock.UtcNow));
        LogSms(logger, message.To, message.Text);
        return Task.FromResult(Result.Success());
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "[DEV SMS] To {To}: {Text}")]
    private static partial void LogSms(ILogger logger, string to, string text);
}
