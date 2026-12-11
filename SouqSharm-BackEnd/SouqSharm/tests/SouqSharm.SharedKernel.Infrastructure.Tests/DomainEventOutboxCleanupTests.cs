using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Infrastructure.Events;
using SouqSharm.SharedKernel.Infrastructure.Persistence;
using SouqSharm.SharedKernel.Infrastructure.Settings;

namespace SouqSharm.SharedKernel.Infrastructure.Tests;

/// <summary>
/// Outbox retention on real PostgreSQL (ADR-0013): dispatched/processed history past 30 days and Dead rows past
/// 90 days are deleted in bounded batches; recent rows, Dead rows inside their manual-inspection window, Dead rows
/// with no death time, and Pending rows of any age (with their processed records) are never deleted.
/// </summary>
public sealed class DomainEventOutboxCleanupTests(PostgresFixture fixture) : IClassFixture<PostgresFixture>
{
    private static readonly DateTimeOffset Now = new(2026, 12, 11, 0, 0, 0, TimeSpan.Zero);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task RunOnce_DeletesOnlyRowsPastTheirRetention_AndNeverPending()
    {
        await using var provider = await BuildProviderAsync(new DomainEventOutboxSettings());
        var oldDispatched = await SeedOutboxAsync(provider, "Dispatched", created: Now.AddDays(-40), dispatched: Now.AddDays(-31));
        var boundaryDispatched = await SeedOutboxAsync(provider, "Dispatched", created: Now.AddDays(-40), dispatched: Now.AddDays(-30));
        var recentDispatched = await SeedOutboxAsync(provider, "Dispatched", created: Now.AddDays(-40), dispatched: Now.AddDays(-29));
        var oldDead = await SeedOutboxAsync(provider, "Dead", created: Now.AddDays(-120), dead: Now.AddDays(-91));
        var recentDead = await SeedOutboxAsync(provider, "Dead", created: Now.AddDays(-120), dead: Now.AddDays(-89));
        var unknownAgeDead = await SeedOutboxAsync(provider, "Dead", created: Now.AddDays(-365), dead: null);
        var ancientPending = await SeedOutboxAsync(provider, "Pending", created: Now.AddDays(-365));

        var oldProcessedOfDispatched = await SeedProcessedAsync(provider, oldDispatched, Now.AddDays(-31));
        var oldProcessedOfGoneEvent = await SeedProcessedAsync(provider, Guid.NewGuid(), Now.AddDays(-31));
        var recentProcessed = await SeedProcessedAsync(provider, recentDispatched, Now.AddDays(-29));
        var oldProcessedOfPending = await SeedProcessedAsync(provider, ancientPending, Now.AddDays(-31));

        var result = await RunCleanupAsync(provider);

        Assert.Equal(1, result.Dispatched);
        Assert.Equal(1, result.Dead);
        Assert.Equal(2, result.Processed);
        Assert.False(result.BatchCapReached);

        var remainingOutbox = await RemainingOutboxIdsAsync(provider);
        Assert.Equal(
            new[] { boundaryDispatched, recentDispatched, recentDead, unknownAgeDead, ancientPending }.OrderBy(id => id),
            remainingOutbox.OrderBy(id => id));

        var remainingProcessed = await RemainingProcessedEventIdsAsync(provider);
        Assert.Equal(
            new[] { recentProcessed, oldProcessedOfPending }.OrderBy(id => id),
            remainingProcessed.OrderBy(id => id));
        Assert.DoesNotContain(oldProcessedOfDispatched, remainingProcessed);
        Assert.DoesNotContain(oldProcessedOfGoneEvent, remainingProcessed);

        // Idempotent: a second run on the same day removes nothing.
        var second = await RunCleanupAsync(provider);
        Assert.Equal(new DomainEventOutboxCleanupResult(0, 0, 0, false), second);
    }

    [Fact]
    public async Task RunOnce_DeletesInBoundedBatches_AndTheCapLeavesTheRestForTheNextRun()
    {
        var settings = new DomainEventOutboxSettings { CleanupBatchSize = 2, CleanupMaxBatchesPerRun = 1 };
        await using var provider = await BuildProviderAsync(settings);
        for (var i = 0; i < 5; i++)
        {
            await SeedOutboxAsync(provider, "Dispatched", created: Now.AddDays(-40), dispatched: Now.AddDays(-31 - i));
        }

        // One batch of two per run: the cap is hit and the rest stays.
        var first = await RunCleanupAsync(provider);
        Assert.Equal(2, first.Dispatched);
        Assert.True(first.BatchCapReached);
        Assert.Equal(3, (await RemainingOutboxIdsAsync(provider)).Count);

        // Without the cap the same batch size drains the rest over several batches in one run.
        settings.CleanupMaxBatchesPerRun = 200;
        var second = await RunCleanupAsync(provider);
        Assert.Equal(3, second.Dispatched);
        Assert.False(second.BatchCapReached);
        Assert.Empty(await RemainingOutboxIdsAsync(provider));
    }

    [Fact]
    public async Task Dispatcher_StampsDeadAtUtcWhenTheFinalAttemptGivesUp()
    {
        var flaky = new FlakyHandler { FailuresBeforeSuccess = int.MaxValue };
        await using var provider = await BuildProviderAsync(
            new DomainEventOutboxSettings(),
            services => services.AddSingleton<IDomainEventHandler<ProductPublished>>(flaky));
        var clock = (FixedTimeProvider)provider.GetRequiredService<TimeProvider>();

        await using (var scope = provider.CreateAsyncScope())
        {
            var platform = scope.ServiceProvider.GetRequiredService<PlatformSettingsDbContext>();
            platform.DomainEventOutbox.Add(
                DomainEventOutboxEntry.From(new ProductPublished(Guid.NewGuid(), Now), Now));
            await platform.SaveChangesAsync(Ct);
        }

        for (var round = 0; round < DomainEventOutboxEntry.MaxAttempts; round++)
        {
            await using var scope = provider.CreateAsyncScope();
            var claimed = await scope.ServiceProvider
                .GetRequiredService<DomainEventOutboxDispatcher>()
                .DispatchOnceAsync(Ct);
            Assert.Equal(1, claimed);
            clock.Now = clock.Now.AddHours(1);
        }

        await using var verifyScope = provider.CreateAsyncScope();
        var verify = verifyScope.ServiceProvider.GetRequiredService<PlatformSettingsDbContext>();
        var row = await verify.DomainEventOutbox.AsNoTracking().SingleAsync(Ct);
        Assert.Equal(DomainEventOutboxStatus.Dead, row.Status);
        Assert.Equal(DomainEventOutboxEntry.MaxAttempts, row.Attempts);
        // The final round ran at Now + 9h; that is the death time retention counts from.
        Assert.Equal(Now.AddHours(DomainEventOutboxEntry.MaxAttempts - 1), row.DeadAtUtc);
    }

    [Fact]
    public void Settings_RejectNonPositiveRetentionAndCleanUpValues()
    {
        Assert.Throws<InvalidOperationException>(() => new DomainEventOutboxSettings { DispatchedRetentionDays = 0 }.Validate());
        Assert.Throws<InvalidOperationException>(() => new DomainEventOutboxSettings { ProcessedRetentionDays = 0 }.Validate());
        Assert.Throws<InvalidOperationException>(() => new DomainEventOutboxSettings { DeadRetentionDays = -1 }.Validate());
        Assert.Throws<InvalidOperationException>(() => new DomainEventOutboxSettings { CleanupBatchSize = 0 }.Validate());
        Assert.Throws<InvalidOperationException>(() => new DomainEventOutboxSettings { CleanupMaxBatchesPerRun = 0 }.Validate());
        Assert.Throws<InvalidOperationException>(() => new DomainEventOutboxSettings { CleanupIntervalHours = 0 }.Validate());
        new DomainEventOutboxSettings().Validate();
    }

    private static async Task<DomainEventOutboxCleanupResult> RunCleanupAsync(ServiceProvider provider)
    {
        await using var scope = provider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<DomainEventOutboxCleanup>().RunOnceAsync(Ct);
    }

    private static async Task<Guid> SeedOutboxAsync(
        ServiceProvider provider,
        string status,
        DateTimeOffset created,
        DateTimeOffset? dispatched = null,
        DateTimeOffset? dead = null)
    {
        var id = Guid.NewGuid();
        await using var scope = provider.CreateAsyncScope();
        var platform = scope.ServiceProvider.GetRequiredService<PlatformSettingsDbContext>();
        var payload = "{}";
        await platform.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO platform.domain_event_outbox
                (id, event_type, payload, occurred_on_utc, created_at_utc, status, attempts, next_attempt_at_utc,
                 dispatched_at_utc, dead_at_utc)
            VALUES ({id}, 'Retention.Test, Tests', {payload}::jsonb, {created}, {created}, {status}, 0, {created},
                    {dispatched}, {dead})
            """,
            Ct);
        return id;
    }

    private static async Task<Guid> SeedProcessedAsync(ServiceProvider provider, Guid eventId, DateTimeOffset processedAt)
    {
        await using var scope = provider.CreateAsyncScope();
        var platform = scope.ServiceProvider.GetRequiredService<PlatformSettingsDbContext>();
        var consumer = $"Retention.Consumer.{eventId:N}";
        await platform.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO platform.domain_event_processed (consumer, event_id, processed_at_utc)
            VALUES ({consumer}, {eventId}, {processedAt})
            """,
            Ct);
        return eventId;
    }

    private static async Task<List<Guid>> RemainingOutboxIdsAsync(ServiceProvider provider)
    {
        await using var scope = provider.CreateAsyncScope();
        var platform = scope.ServiceProvider.GetRequiredService<PlatformSettingsDbContext>();
        return await platform.DomainEventOutbox.AsNoTracking().Select(e => e.Id).ToListAsync(Ct);
    }

    private static async Task<List<Guid>> RemainingProcessedEventIdsAsync(ServiceProvider provider)
    {
        await using var scope = provider.CreateAsyncScope();
        var platform = scope.ServiceProvider.GetRequiredService<PlatformSettingsDbContext>();
        return await platform.DomainEventProcessed.AsNoTracking().Select(e => e.EventId).ToListAsync(Ct);
    }

    private async Task<ServiceProvider> BuildProviderAsync(
        DomainEventOutboxSettings settings,
        Action<IServiceCollection>? configure = null)
    {
        if (fixture.SkipReason is not null)
        {
            Assert.Skip(fixture.SkipReason);
        }

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<TimeProvider>(new FixedTimeProvider(Now));
        services.AddScoped<ICurrentUser, TestCurrentUser>();
        configure?.Invoke(services);
        services.AddModuleDbContext<PlatformSettingsDbContext>(fixture.ConnectionString!, PlatformSettingsDbContext.SchemaName);
        services.AddDomainEventOutbox(settings);
        var provider = services.BuildServiceProvider(validateScopes: true);

        await using var scope = provider.CreateAsyncScope();
        var platform = scope.ServiceProvider.GetRequiredService<PlatformSettingsDbContext>();
        try
        {
            await platform.GetService<IRelationalDatabaseCreator>().CreateTablesAsync(Ct);
        }
        catch (PostgresException exception) when (exception.SqlState is PostgresErrorCodes.DuplicateTable or PostgresErrorCodes.DuplicateSchema)
        {
            // Another test of this class created them already.
        }

        // Tests of this class share one container: start each from empty outbox tables.
        await platform.Database.ExecuteSqlRawAsync(
            "DELETE FROM platform.domain_event_processed; DELETE FROM platform.domain_event_outbox;", Ct);
        return provider;
    }
}
