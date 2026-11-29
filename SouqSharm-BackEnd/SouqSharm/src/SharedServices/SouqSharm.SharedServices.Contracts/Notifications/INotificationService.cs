using SouqSharm.SharedKernel.Results;

namespace SouqSharm.SharedServices.Contracts.Notifications;

/// <summary>
/// What modules call to notify a user. It picks the template, the user's language and preferred channels,
/// then uses the channel providers (<see cref="IEmailSender"/>, <see cref="ISmsSender"/>, <see cref="IWhatsAppSender"/>).
/// Modules never call channel providers directly.
/// </summary>
public interface INotificationService
{
    Task<Result> NotifyAsync(NotificationRequest request, CancellationToken cancellationToken = default);
}

/// <param name="TemplateKey">Catalog-style key of the message template, e.g. "ORD.Order.Confirmed".</param>
/// <param name="Channels">Restrict to these channels; null = the user's preferences.</param>
public sealed record NotificationRequest(
    Guid RecipientUserId,
    string TemplateKey,
    IReadOnlyDictionary<string, string> Parameters,
    IReadOnlyCollection<NotificationChannel>? Channels = null);

public enum NotificationChannel
{
    InApp = 0,
    Push = 1,
    Email = 2,
    Sms = 3,
    WhatsApp = 4,
}
