using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Infrastructure.Events;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedServices.Contracts.Notifications;
using SouqSharm.SharedServices.NotificationCenter.Application.Abstractions;
using SouqSharm.SharedServices.NotificationCenter.Application.Sending;
using SouqSharm.SharedServices.NotificationCenter.Application.Templates;
using SouqSharm.SharedServices.NotificationCenter.Infrastructure.Persistence;

namespace SouqSharm.SharedServices.NotificationCenter.Tests;

/// <summary>
/// Persist-then-push (ADR-0015): the realtime push happens after the inbox row is saved, and a broken or absent
/// realtime transport never blocks the save or the queued email — SignalR is the doorbell, not the record.
/// </summary>
public sealed class RealtimePushTests(OutboxDatabaseFixture fixture) : IClassFixture<OutboxDatabaseFixture>
{
    private const string Templates = """
        { "templates": { "T.Push": {
            "channels": [ "InApp", "Email" ],
            "title": { "en": "Hi", "ar": "أهلاً", "ru": "Привет" },
            "body":  { "en": "Order {order}", "ar": "الطلب {order}", "ru": "Заказ {order}" } } } }
        """;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task SavedNotification_IsPushedToItsOwner_WithTheInboxShape()
    {
        var userId = Guid.CreateVersion7();
        var pusher = new RecordingPusher();

        await using (var scope = fixture.Services().CreateAsyncScope())
        {
            var result = await Service(scope.ServiceProvider, userId, pusher)
                .NotifyAsync(Request(userId), Ct);
            Assert.True(result.IsSuccess);
        }

        var push = Assert.Single(pusher.Pushed);
        Assert.Equal(userId, push.UserId);
        Assert.Equal("T.Push", push.Type);
        Assert.Equal("Hi", push.Title);
        Assert.Equal("Order SO-9", push.Body);
        Assert.Null(push.ReadAtUtc);

        await using var verify = fixture.Services().CreateAsyncScope();
        var context = verify.ServiceProvider.GetRequiredService<NotificationCenterDbContext>();
        var saved = await context.Notifications.AsNoTracking().SingleAsync(n => n.UserId == userId, Ct);
        Assert.Equal(saved.Id, push.Id);
        // PostgreSQL timestamptz keeps microseconds; the push carries the in-memory value.
        Assert.True(Math.Abs((saved.CreatedAtUtc - push.CreatedAtUtc).TotalMilliseconds) < 1);
    }

    [Fact]
    public async Task FailingRealtimeTransport_StillSavesTheInboxRowAndQueuesTheEmail()
    {
        var userId = Guid.CreateVersion7();

        await using (var scope = fixture.Services().CreateAsyncScope())
        {
            var result = await Service(scope.ServiceProvider, userId, new ThrowingPusher())
                .NotifyAsync(Request(userId), Ct);
            Assert.True(result.IsSuccess);
        }

        await using var verify = fixture.Services().CreateAsyncScope();
        var context = verify.ServiceProvider.GetRequiredService<NotificationCenterDbContext>();
        Assert.Equal(1, await context.Notifications.CountAsync(n => n.UserId == userId, Ct));
        var recipientPrefix = userId.ToString("N")[..8];
        Assert.Equal(1, await context.OutboxMessages.CountAsync(
            m => m.TemplateKey == "T.Push" && m.Recipient.Contains(recipientPrefix), Ct));
    }

    private static NotificationRequest Request(Guid userId) =>
        new(userId, "T.Push", new Dictionary<string, string> { ["order"] = "SO-9" });

    private static NotificationService Service(IServiceProvider services, Guid userId, IRealtimeNotificationPusher pusher) =>
        ActivatorUtilities.CreateInstance<NotificationService>(
            services,
            TemplateCatalog.Load([("t.notifications.json", Templates)]),
            new Recipients(userId),
            pusher,
            new DomainEventIdempotency(services.GetRequiredService<IClock>()));

    private sealed class RecordingPusher : IRealtimeNotificationPusher
    {
        public List<RealtimeNotification> Pushed { get; } = [];

        public Task PushAsync(RealtimeNotification notification, CancellationToken cancellationToken = default)
        {
            Pushed.Add(notification);
            return Task.CompletedTask;
        }
    }

    private sealed class ThrowingPusher : IRealtimeNotificationPusher
    {
        public Task PushAsync(RealtimeNotification notification, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("Realtime transport is down.");
    }

    private sealed class Recipients(Guid userId) : INotificationRecipientDirectory
    {
        public Task<NotificationRecipient?> FindAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult<NotificationRecipient?>(
                id == userId
                    ? new NotificationRecipient(id, $"push-{id:N}@example.com", null, LanguageCode.English)
                    : null);
    }
}
