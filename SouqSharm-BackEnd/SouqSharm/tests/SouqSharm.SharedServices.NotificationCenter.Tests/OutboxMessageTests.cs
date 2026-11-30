using SouqSharm.SharedServices.NotificationCenter.Domain.Notifications;
using SouqSharm.SharedServices.NotificationCenter.Domain.Outbox;

namespace SouqSharm.SharedServices.NotificationCenter.Tests;

public sealed class OutboxMessageTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 10, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan[] Delays = [TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5)];

    [Fact]
    public void NewMessage_IsPendingAndDueAtOnce()
    {
        var message = OutboxMessage.Create(DeliveryChannel.Email, "a@example.com", "{\"x\":1}", Now);

        Assert.Equal(OutboxStatus.Pending, message.Status);
        Assert.True(message.IsDue(Now));
        Assert.Equal(0, message.Attempts);
    }

    [Fact]
    public void Sent_IsFinal_AndASecretIsWiped()
    {
        var message = OutboxMessage.Create(DeliveryChannel.Email, "a@example.com", "{\"code\":\"123456\"}", Now, containsSecret: true);

        message.MarkSent("smtp", Now);

        Assert.Equal(OutboxStatus.Sent, message.Status);
        Assert.Equal(OutboxMessage.WipedPayload, message.Payload);
        Assert.Equal("smtp", message.Provider);
        Assert.Equal(1, message.Attempts);
        Assert.Throws<InvalidOperationException>(() => message.MarkSent("smtp", Now));
    }

    [Fact]
    public void Failure_SchedulesTheNextAttempt_ThenDiesAfterMaxAttempts()
    {
        var message = OutboxMessage.Create(DeliveryChannel.Email, "a@example.com", "{}", Now, containsSecret: true);

        message.MarkFailed("smtp", "SMTP.Timeout", Now, maxAttempts: 3, Delays);
        Assert.Equal(OutboxStatus.Pending, message.Status);
        Assert.Equal(Now + TimeSpan.FromMinutes(1), message.NextAttemptAtUtc);
        Assert.False(message.IsDue(Now));

        message.MarkFailed("smtp", "SMTP.Timeout", Now, maxAttempts: 3, Delays);
        Assert.Equal(Now + TimeSpan.FromMinutes(5), message.NextAttemptAtUtc);

        message.MarkFailed("smtp", "SMTP.Timeout", Now, maxAttempts: 3, Delays);
        Assert.Equal(OutboxStatus.Dead, message.Status);
        Assert.Equal("SMTP.Timeout", message.LastError);
        Assert.Equal(OutboxMessage.WipedPayload, message.Payload);
    }

    [Fact]
    public void Expired_IsNeverSent()
    {
        var message = OutboxMessage.Create(DeliveryChannel.Email, "a@example.com", "{}", Now, expiresAtUtc: Now.AddMinutes(10));

        Assert.False(message.IsExpired(Now));
        Assert.True(message.IsExpired(Now.AddMinutes(10)));
        message.Expire(Now.AddMinutes(10));
        Assert.Equal(OutboxStatus.Expired, message.Status);
        Assert.Equal(0, message.Attempts);
    }

    [Fact]
    public void Notification_MarkRead_KeepsTheFirstReadTime()
    {
        var notification = Notification.Create(Guid.NewGuid(), "ID.Password.Changed", "Title", "Body", null, Now);

        Assert.True(notification.MarkRead(Now));
        Assert.False(notification.MarkRead(Now.AddHours(1)));
        Assert.Equal(Now, notification.ReadAtUtc);
    }
}
