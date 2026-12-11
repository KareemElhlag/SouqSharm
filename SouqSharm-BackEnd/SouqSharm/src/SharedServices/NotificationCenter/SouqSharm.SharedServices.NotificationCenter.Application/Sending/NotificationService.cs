using System.Text.Json;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Results;
using SouqSharm.SharedServices.Contracts.Notifications;
using SouqSharm.SharedServices.NotificationCenter.Application.Abstractions;
using SouqSharm.SharedServices.NotificationCenter.Application.Templates;
using SouqSharm.SharedServices.NotificationCenter.Domain.Errors;
using SouqSharm.SharedServices.NotificationCenter.Domain.Notifications;
using SouqSharm.SharedServices.NotificationCenter.Domain.Outbox;

namespace SouqSharm.SharedServices.NotificationCenter.Application.Sending;

/// <summary>
/// The one entry point modules use: template + recipient + parameters → in-app notification and/or outbox messages,
/// saved together. Unknown templates and missing parameters are programming errors (exceptions); an unknown recipient is
/// a <see cref="NotificationCenterErrors.RecipientNotFound"/> failure.
/// </summary>
public sealed class NotificationService(
    TemplateCatalog templates,
    INotificationRecipientDirectory recipients,
    INotificationRepository notifications,
    IOutboxRepository outbox,
    INotificationCenterUnitOfWork unitOfWork,
    IOutboxSignal signal,
    IDomainEventIdempotency idempotency,
    IRealtimeNotificationPusher realtime,
    IClock clock) : INotificationService
{
    public Task<Result> NotifyAsync(NotificationRequest request, CancellationToken cancellationToken = default) =>
        NotifyCoreAsync(request, consumer: null, eventId: null, cancellationToken);

    /// <summary>
    /// Idempotent form for domain-event consumers: the processed record is added to this unit of work and saved
    /// with the notification/outbox rows in one SaveChanges. Inside the dispatcher's transaction this context
    /// joins it (IJoinsAmbientTransaction), so notice, processed record and dispatch mark commit or roll back
    /// together; outside it, the single SaveChanges is the atomic unit. A redelivery finds the processed record
    /// and sends nothing.
    /// </summary>
    public Task<Result> NotifyOnceAsync(
        NotificationRequest request,
        string consumer,
        Guid eventId,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(consumer);
        return NotifyCoreAsync(request, consumer, eventId, cancellationToken);
    }

    private async Task<Result> NotifyCoreAsync(
        NotificationRequest request,
        string? consumer,
        Guid? eventId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!templates.TryGet(request.TemplateKey, out var template))
        {
            throw new InvalidOperationException($"Unknown notification template {request.TemplateKey}.");
        }

        if (consumer is not null
            && await idempotency.HasProcessedAsync(unitOfWork, consumer, eventId!.Value, cancellationToken).ConfigureAwait(false))
        {
            return Result.Success();
        }

        var recipient = await recipients.FindAsync(request.RecipientUserId, cancellationToken).ConfigureAwait(false);
        if (recipient is null)
        {
            return NotificationCenterErrors.RecipientNotFound;
        }

        var message = TemplateCatalog.Render(template, recipient.Language, request.Parameters);
        var channels = request.Channels is null ? template.Channels : template.Channels.Intersect(request.Channels).ToArray();
        var now = clock.UtcNow;
        var queued = false;
        Notification? saved = null;

        if (channels.Contains(NotificationChannel.InApp))
        {
            saved = Notification.Create(recipient.UserId, template.Key, message.Title, message.Body, data: null, now);
            notifications.Add(saved);
        }

        if (channels.Contains(NotificationChannel.Email) && !string.IsNullOrWhiteSpace(recipient.Email))
        {
            var email = new EmailMessage(recipient.Email, message.Title, EmailLayout.Html(recipient.Language, message.Title, message.Body), message.Body);
            outbox.Add(OutboxMessage.Create(DeliveryChannel.Email, recipient.Email, JsonSerializer.Serialize(email), now, templateKey: template.Key));
            queued = true;
        }

        if (consumer is not null)
        {
            idempotency.MarkProcessed(unitOfWork, consumer, eventId!.Value);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        if (queued)
        {
            WakeOutboxDispatcher();
        }

        if (saved is not null)
        {
            await PushRealtimeAsync(saved, cancellationToken).ConfigureAwait(false);
        }

        return Result.Success();
    }

    /// <summary>
    /// Wakes the email dispatcher only once the queued row is committed: inside a transaction (the domain-event
    /// dispatcher's, which this context joined) the wake waits for the commit, like the realtime push below.
    /// Ringing before the commit would be consumed while the row is still invisible to the dispatcher, leaving
    /// the email to its next poll, and a rollback would ring for a message that does not exist. Standalone, the
    /// save above already committed and the wake goes now.
    /// </summary>
    private void WakeOutboxDispatcher()
    {
        if (!unitOfWork.TryEnqueuePostCommitAction(_ =>
            {
                signal.Notify();
                return Task.CompletedTask;
            }))
        {
            signal.Notify();
        }
    }

    /// <summary>
    /// Instant delivery, strictly after the save: the inbox row is the record, SignalR is only the doorbell.
    /// Inside a transaction (the domain-event dispatcher's, which this context joined) the push waits for the
    /// commit, so a rollback never announces a notification that does not exist; standalone, the save above
    /// already committed and the push goes now. Either way a push failure changes nothing — the notification
    /// stays in the inbox and the queued email is untouched.
    /// </summary>
    private async Task PushRealtimeAsync(Notification saved, CancellationToken cancellationToken)
    {
        var push = new RealtimeNotification(
            saved.Id, saved.UserId, saved.TemplateKey, saved.Title, saved.Body, saved.Data, saved.CreatedAtUtc, saved.ReadAtUtc);

        async Task SendAsync(CancellationToken ct)
        {
            try
            {
                await realtime.PushAsync(push, ct).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // Best-effort by contract (the pusher logs it): never fail the save, never re-send the email.
            }
        }

        if (!unitOfWork.TryEnqueuePostCommitAction(SendAsync))
        {
            await SendAsync(cancellationToken).ConfigureAwait(false);
        }
    }
}
