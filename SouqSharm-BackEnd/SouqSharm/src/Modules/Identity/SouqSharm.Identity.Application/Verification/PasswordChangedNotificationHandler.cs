using System.Globalization;
using SouqSharm.Identity.Domain.Notifications;
using SouqSharm.Identity.Domain.Users.Events;
using SouqSharm.SharedServices.Contracts.Notifications;

namespace SouqSharm.Identity.Application.Verification;

/// <summary>
/// The password-changed alert (in-app + email, no secret) as a domain-event consumer (ADR-0014): it used to be
/// sent explicitly after the change/reset committed; now the PasswordChanged event carries it through the
/// transactional outbox, so a crash after the commit cannot lose the alert and redelivery cannot repeat it.
/// The one-time codes themselves (email confirmation, password reset) stay explicit: they are short-lived
/// secrets queued post-commit by <see cref="OtpService"/>, never domain events.
/// </summary>
internal sealed class PasswordChangedNotificationHandler(INotificationService notifications)
    : DomainEventNotificationHandler<PasswordChanged>(notifications)
{
    public override Task HandleAsync(PasswordChanged domainEvent, CancellationToken cancellationToken)
    {
        var time = domainEvent.OccurredOnUtc.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
        return NotifyOnceAsync(
            domainEvent,
            new NotificationRequest(
                domainEvent.UserId.Value,
                IdentityNotifications.PasswordChanged,
                new Dictionary<string, string> { ["time"] = time }),
            cancellationToken);
    }
}
