using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SouqSharm.SharedKernel.Errors;
using SouqSharm.SharedKernel.Results;
using SouqSharm.SharedServices.Contracts.Notifications;

namespace SouqSharm.SharedServices.Notifications.Email;

/// <summary>Configuration section "Notifications:Smtp" (password from a secret store / environment variable).</summary>
public sealed class SmtpSettings
{
    public const string SectionName = "Notifications:Smtp";

    public string Host { get; set; } = string.Empty;

    public int Port { get; set; } = 587;

    public bool EnableSsl { get; set; } = true;

    public string? UserName { get; set; }

    public string? Password { get; set; }

    public string FromAddress { get; set; } = "no-reply@souqsharm.com";

    public string FromName { get; set; } = "SouqSharm";
}

/// <summary>Any SMTP server (Microsoft 365, Google Workspace, Amazon SES SMTP, Mailgun…). Provider name: "smtp".</summary>
internal sealed partial class SmtpEmailSender(IOptions<SmtpSettings> options, ILogger<SmtpEmailSender> logger) : IEmailSender
{
    public string Name => "smtp";

    public async Task<Result> SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);
        var settings = options.Value;

        using var mail = new MailMessage
        {
            From = new MailAddress(settings.FromAddress, settings.FromName),
            Subject = message.Subject,
            Body = message.HtmlBody,
            IsBodyHtml = true,
        };
        mail.To.Add(message.To);
        if (message.PlainTextBody is not null)
        {
            mail.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(message.PlainTextBody, null, "text/plain"));
        }

        using var client = new SmtpClient(settings.Host, settings.Port) { EnableSsl = settings.EnableSsl };
        if (!string.IsNullOrEmpty(settings.UserName))
        {
            client.Credentials = new NetworkCredential(settings.UserName, settings.Password);
        }

        try
        {
            await client.SendMailAsync(mail, cancellationToken);
            return Result.Success();
        }
        catch (SmtpException exception)
        {
            LogSmtpFailure(logger, exception, exception.StatusCode.ToString());
            return Result.Failure(new Error(SharedKernelErrorCodes.General.Unexpected));
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "SMTP send failed with status {Status}.")]
    private static partial void LogSmtpFailure(ILogger logger, Exception exception, string status);
}
