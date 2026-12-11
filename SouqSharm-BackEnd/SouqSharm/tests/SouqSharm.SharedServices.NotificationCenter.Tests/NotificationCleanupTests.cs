using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using SouqSharm.SharedServices.NotificationCenter.Application.Sending;
using SouqSharm.SharedServices.NotificationCenter.Domain.Notifications;
using SouqSharm.SharedServices.NotificationCenter.Domain.Outbox;
using SouqSharm.SharedServices.NotificationCenter.Infrastructure.Persistence;
using SouqSharm.SharedServices.NotificationCenter.Infrastructure.Sending;

namespace SouqSharm.SharedServices.NotificationCenter.Tests;

/// <summary>
/// Notification retention on real PostgreSQL: read notifications past 90 days and finished outbox rows past
/// 30 days are deleted in bounded SKIP LOCKED batches; unread notifications, Pending rows of any age, recent
/// rows, and finished rows with no completion time are never deleted. Retention is unchanged - only the
/// delete shape is bounded (the documented residue in docs/build/10-notifications.md and ADR-0013).
/// </summary>
public sealed class NotificationCleanupTests(OutboxDatabaseFixture fixture) : IClassFixture<OutboxDatabaseFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task RunOnce_DeletesOnlyRowsPastTheirRetention_AndNeverUnreadOrPending()
    {
        var now = DateTimeOffset.UtcNow;
        var userId = Guid.CreateVersion7();
        var prefix = "cleanup-" + Guid.NewGuid().ToString("N");

        await SeedNotificationAsync(userId, created: now.AddDays(-100), read: now.AddDays(-91));
        await SeedNotificationAsync(userId, created: now.AddDays(-100), read: now.AddDays(-90).AddHours(1));
        await SeedNotificationAsync(userId, created: now.AddDays(-2), read: now.AddDays(-1));
        await SeedNotificationAsync(userId, created: now.AddDays(-365), read: null);

        await SeedMessageAsync($"{prefix}-old-sent@example.com", m => m.MarkSent("fake", now.AddDays(-31)), now.AddDays(-32));
        await SeedMessageAsync(
            $"{prefix}-old-dead@example.com",
            m => m.MarkFailed("fake", "down", now.AddDays(-31), maxAttempts: 1, [TimeSpan.FromMinutes(1)]),
            now.AddDays(-32));
        await SeedMessageAsync($"{prefix}-old-expired@example.com", m => m.Expire(now.AddDays(-31)), now.AddDays(-32));
        await SeedMessageAsync($"{prefix}-boundary-sent@example.com", m => m.MarkSent("fake", now.AddDays(-30).AddHours(1)), now.AddDays(-31));
        await SeedMessageAsync($"{prefix}-recent-sent@example.com", m => m.MarkSent("fake", now.AddDays(-1)), now.AddDays(-1));
        await SeedMessageAsync($"{prefix}-ancient-pending@example.com", _ => { }, now.AddDays(-365));
        await SeedFinishedMessageWithoutCompletionTimeAsync($"{prefix}-unknown-age@example.com", now.AddDays(-365));

        var result = await Cleanup(new OutboxSettings()).RunOnceAsync(Ct);

        Assert.Equal(1, result.Notifications);
        Assert.Equal(3, result.Messages);
        Assert.False(result.BatchCapReached);
        Assert.Equal(3, await RemainingNotificationsAsync(userId));
        Assert.Equal(4, await RemainingMessagesAsync(prefix));

        // Idempotent: a second run on the same day removes nothing.
        var second = await Cleanup(new OutboxSettings()).RunOnceAsync(Ct);
        Assert.Equal(new NotificationCleanupResult(0, 0, false), second);
    }

    [Fact]
    public async Task RunOnce_DeletesInBoundedBatches_AndTheCapLeavesTheRestForTheNextRun()
    {
        var now = DateTimeOffset.UtcNow;
        var userId = Guid.CreateVersion7();
        var prefix = "cleanup-cap-" + Guid.NewGuid().ToString("N");
        for (var i = 0; i < 5; i++)
        {
            await SeedNotificationAsync(userId, created: now.AddDays(-100 - i), read: now.AddDays(-91 - i));
            await SeedMessageAsync($"{prefix}-{i}@example.com", m => m.MarkSent("fake", now.AddDays(-31 - i)), now.AddDays(-32 - i));
        }

        // One batch of two per category per run: the cap is hit and the rest stays.
        var settings = new OutboxSettings { CleanupBatchSize = 2, CleanupMaxBatchesPerRun = 1 };
        var first = await Cleanup(settings).RunOnceAsync(Ct);
        Assert.Equal(2, first.Notifications);
        Assert.Equal(2, first.Messages);
        Assert.True(first.BatchCapReached);
        Assert.Equal(3, await RemainingNotificationsAsync(userId));
        Assert.Equal(3, await RemainingMessagesAsync(prefix));

        // Without the cap the same batch size drains the rest over several batches in one run.
        settings.CleanupMaxBatchesPerRun = 200;
        var second = await Cleanup(settings).RunOnceAsync(Ct);
        Assert.Equal(3, second.Notifications);
        Assert.Equal(3, second.Messages);
        Assert.False(second.BatchCapReached);
        Assert.Equal(0, await RemainingNotificationsAsync(userId));
        Assert.Equal(0, await RemainingMessagesAsync(prefix));
    }

    [Fact]
    public void Settings_RejectNonPositiveCleanUpValues()
    {
        Assert.Throws<InvalidOperationException>(() => new OutboxSettings { CleanupBatchSize = 0 }.Validate());
        Assert.Throws<InvalidOperationException>(() => new OutboxSettings { CleanupMaxBatchesPerRun = 0 }.Validate());
        new OutboxSettings().Validate();
    }

    private NotificationCleanup Cleanup(OutboxSettings settings) =>
        new(
            fixture.Services().GetRequiredService<IServiceScopeFactory>(),
            settings,
            NullLogger<NotificationCleanup>.Instance);

    private async Task SeedNotificationAsync(Guid userId, DateTimeOffset created, DateTimeOffset? read)
    {
        await using var scope = fixture.Services().CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<NotificationCenterDbContext>();
        var notification = Notification.Create(userId, "T.Cleanup", "Title", "Body", null, created);
        if (read is not null)
        {
            notification.MarkRead(read.Value);
        }

        db.Notifications.Add(notification);
        await db.SaveChangesAsync(Ct);
    }

    private async Task SeedMessageAsync(string recipient, Action<OutboxMessage> finish, DateTimeOffset created)
    {
        await using var scope = fixture.Services().CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<NotificationCenterDbContext>();
        var message = OutboxMessage.Create(DeliveryChannel.Email, recipient, "{}", created);
        finish(message);
        db.OutboxMessages.Add(message);
        await db.SaveChangesAsync(Ct);
    }

    private async Task SeedFinishedMessageWithoutCompletionTimeAsync(string recipient, DateTimeOffset created)
    {
        // The domain always stamps CompletedAtUtc on a final row; only a legacy/manual row can lack it.
        await using var scope = fixture.Services().CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<NotificationCenterDbContext>();
        var id = Guid.NewGuid();
        var payload = "{}";
        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO notifications.outbox_messages
                (id, channel, recipient, payload, contains_secret, status, attempts, created_at_utc, next_attempt_at_utc,
                 completed_at_utc)
            VALUES ({id}, 'Email', {recipient}, {payload}::jsonb, false, 'Sent', 1, {created}, {created}, NULL)
            """,
            Ct);
    }

    private async Task<int> RemainingNotificationsAsync(Guid userId)
    {
        await using var scope = fixture.Services().CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<NotificationCenterDbContext>()
            .Notifications.CountAsync(n => n.UserId == userId, Ct);
    }

    private async Task<int> RemainingMessagesAsync(string recipientPrefix)
    {
        await using var scope = fixture.Services().CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<NotificationCenterDbContext>()
            .OutboxMessages.CountAsync(m => m.Recipient.StartsWith(recipientPrefix), Ct);
    }
}
