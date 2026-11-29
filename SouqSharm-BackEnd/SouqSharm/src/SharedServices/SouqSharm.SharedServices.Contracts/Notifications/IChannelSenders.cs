using SouqSharm.SharedKernel.Results;
using SouqSharm.SharedServices.Contracts.Providers;

namespace SouqSharm.SharedServices.Contracts.Notifications;

public interface IEmailSender : IProvider
{
    Task<Result> SendAsync(EmailMessage message, CancellationToken cancellationToken = default);
}

public interface ISmsSender : IProvider
{
    Task<Result> SendAsync(SmsMessage message, CancellationToken cancellationToken = default);
}

/// <summary>WhatsApp Business messages use pre-approved templates, so the contract is template-based.</summary>
public interface IWhatsAppSender : IProvider
{
    Task<Result> SendTemplateAsync(WhatsAppTemplateMessage message, CancellationToken cancellationToken = default);
}

public sealed record EmailMessage(string To, string Subject, string HtmlBody, string? PlainTextBody = null);

/// <param name="To">E.164 phone number, e.g. "+201001234567".</param>
public sealed record SmsMessage(string To, string Text);

/// <param name="LanguageCode">WhatsApp template language, e.g. "ar", "en".</param>
public sealed record WhatsAppTemplateMessage(
    string To,
    string TemplateName,
    string LanguageCode,
    IReadOnlyList<string> Parameters);
