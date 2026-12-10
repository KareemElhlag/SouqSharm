using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Domain;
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

    /// <summary>
    /// The domain-event consumer form: the notice and the consumer's
    /// <c>platform.domain_event_processed</c> record are saved in one SaveChanges (inside the dispatcher's
    /// transaction when there is one), so at-least-once redelivery of the same event never creates a second
    /// notice. <paramref name="consumer"/> is the handler identity the dispatcher records
    /// (<c>GetType().FullName</c>). Already processed = success, nothing sent.
    /// </summary>
    Task<Result> NotifyOnceAsync(
        NotificationRequest request,
        string consumer,
        Guid eventId,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Base for a module's notification consumer: one <see cref="IDomainEventHandler{TEvent}"/> per event that
/// notifies, in the module's Application layer, registered automatically by assembly scanning. The notice goes
/// through <see cref="INotificationService.NotifyOnceAsync"/> under this handler's identity, so redelivery is
/// a no-op. A recipient-not-found failure is skipped (the account is gone; the dispatcher still records the
/// delivery), exactly as the explicit notices behaved; exceptions propagate so the outbox retries.
/// </summary>
public abstract class DomainEventNotificationHandler<TEvent>(INotificationService notifications)
    : IDomainEventHandler<TEvent>
    where TEvent : IDomainEvent
{
    public abstract Task HandleAsync(TEvent domainEvent, CancellationToken cancellationToken);

    /// <summary>Sends the notice once for this event; a failure result (recipient not found) is skipped.</summary>
    protected async Task NotifyOnceAsync(TEvent domainEvent, NotificationRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        _ = await notifications
            .NotifyOnceAsync(request, GetType().FullName ?? GetType().Name, domainEvent.EventId, cancellationToken)
            .ConfigureAwait(false);
    }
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
