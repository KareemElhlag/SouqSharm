using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Infrastructure.Events;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedServices.Contracts.Notifications;
using SouqSharm.SharedServices.NotificationCenter.Application.Sending;
using SouqSharm.SharedServices.NotificationCenter.Application.Templates;
using SouqSharm.SharedServices.NotificationCenter.Infrastructure.Persistence;

namespace SouqSharm.SharedServices.NotificationCenter.Tests;

/// <summary>
/// NotifyOnceAsync on real PostgreSQL (ADR-0014): the notice and the domain_event_processed record commit in
/// one SaveChanges, so an at-least-once redelivery creates neither a second in-app notice nor a second email.
/// </summary>
public sealed class NotifyOnceTests(OutboxDatabaseFixture fixture) : IClassFixture<OutboxDatabaseFixture>
{
    private const string Templates = """
        { "templates": { "T.Once": {
            "channels": [ "InApp", "Email" ],
            "title": { "en": "Hi", "ar": "أهلاً", "ru": "Привет" },
            "body":  { "en": "Order {order}", "ar": "الطلب {order}", "ru": "Заказ {order}" } } } }
        """;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task SameConsumerAndEvent_Twice_SavesOneNoticeOneEmailAndOneProcessedRecord()
    {
        var userId = Guid.CreateVersion7();
        var eventId = Guid.CreateVersion7();
        var consumer = "Tests.Consumer." + Guid.NewGuid().ToString("N");
        var request = new NotificationRequest(
            userId, "T.Once", new Dictionary<string, string> { ["order"] = "SO-1" });

        // The fixture creates only the notification schema; platform tables belong to PlatformSettingsDbContext
        // migrations in production, so create the processed table here exactly as that migration does.
        await using (var setup = fixture.Services().CreateAsyncScope())
        {
            var db = setup.ServiceProvider.GetRequiredService<NotificationCenterDbContext>().Database;
            await db.ExecuteSqlRawAsync(
                "CREATE SCHEMA IF NOT EXISTS platform; " +
                "CREATE TABLE IF NOT EXISTS platform.domain_event_processed (" +
                "consumer character varying(512) NOT NULL, event_id uuid NOT NULL, " +
                "processed_at_utc timestamp with time zone NOT NULL, " +
                "CONSTRAINT pk_domain_event_processed PRIMARY KEY (consumer, event_id));",
                Ct);
        }

        // Two scopes, like two deliveries: the second must find the processed record in the database.
        await using (var scope = fixture.Services().CreateAsyncScope())
        {
            var result = await Service(scope.ServiceProvider, userId).NotifyOnceAsync(request, consumer, eventId, Ct);
            Assert.True(result.IsSuccess);
        }

        await using (var scope = fixture.Services().CreateAsyncScope())
        {
            var result = await Service(scope.ServiceProvider, userId).NotifyOnceAsync(request, consumer, eventId, Ct);
            Assert.True(result.IsSuccess);
        }

        await using var verify = fixture.Services().CreateAsyncScope();
        var context = verify.ServiceProvider.GetRequiredService<NotificationCenterDbContext>();
        Assert.Equal(1, await context.Notifications.CountAsync(n => n.UserId == userId, Ct));
        // Exact recipient: version-7 ids share their timestamp prefix, so a prefix match could count other tests.
        Assert.Equal(1, await context.OutboxMessages.CountAsync(
            m => m.TemplateKey == "T.Once" && m.Recipient == $"once-{userId:N}@example.com", Ct));
        Assert.Equal(1, await context.Set<ProcessedDomainEvent>().CountAsync(p => p.Consumer == consumer && p.EventId == eventId, Ct));
    }

    private static NotificationService Service(IServiceProvider services, Guid userId) =>
        ActivatorUtilities.CreateInstance<NotificationService>(
            services,
            TemplateCatalog.Load([("t.notifications.json", Templates)]),
            new Recipients(userId),
            new DomainEventIdempotency(services.GetRequiredService<IClock>()));

    private sealed class Recipients(Guid userId) : INotificationRecipientDirectory
    {
        public Task<NotificationRecipient?> FindAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult<NotificationRecipient?>(
                id == userId
                    ? new NotificationRecipient(id, $"once-{id:N}@example.com", null, LanguageCode.English)
                    : null);
    }
}
