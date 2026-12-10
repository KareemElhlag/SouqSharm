using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Errors;
using SouqSharm.SharedKernel.Infrastructure.Events;
using SouqSharm.SharedKernel.Infrastructure.Persistence;
using SouqSharm.SharedKernel.Infrastructure.Settings;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.SharedKernel.Infrastructure.Tests;

/// <summary>A context that joins ambient transactions and raises events, in its own schema.</summary>
internal sealed class JoiningCatalogDbContext(DbContextOptions<JoiningCatalogDbContext> options)
    : ModuleDbContext(options), IJoinsAmbientTransaction
{
    public const string SchemaName = "joining_test";

    public DbSet<Product> Products => Set<Product>();

    protected override string Schema => SchemaName;

    protected override void ConfigureModel(ModelBuilder modelBuilder) =>
        modelBuilder.Entity<Product>(product =>
        {
            product.HasKey(p => p.Id);
            product.Ignore(p => p.DomainEvents);
        });
}

/// <summary>Fails the first <see cref="FailuresBeforeSuccess"/> invocations, then records.</summary>
internal sealed class FlakyHandler : IDomainEventHandler<ProductPublished>
{
    public int FailuresBeforeSuccess { get; set; }

    public int Invocations { get; private set; }

    public List<ProductPublished> Received { get; } = [];

    public Task HandleAsync(ProductPublished domainEvent, CancellationToken cancellationToken)
    {
        Invocations++;
        if (Invocations <= FailuresBeforeSuccess)
        {
            throw new InvalidOperationException("consumer is down");
        }

        Received.Add(domainEvent);
        return Task.CompletedTask;
    }
}

/// <summary>A second, distinct consumer type (processed records are per consumer type).</summary>
internal sealed class SecondRecordingHandler : IDomainEventHandler<ProductPublished>
{
    public int Invocations { get; private set; }

    public Task HandleAsync(ProductPublished domainEvent, CancellationToken cancellationToken)
    {
        Invocations++;
        return Task.CompletedTask;
    }
}

internal readonly record struct SampleId(Guid Value);

[Flags]
internal enum SampleFlags
{
    None = 0,
    Alpha = 1,
    Beta = 2,
}

internal sealed record SampleEvent(SampleId SampleId, SampleFlags Flags, string Note, DateTimeOffset At) : DomainEvent(At);

/// <summary>
/// The transactional domain-event outbox on real PostgreSQL: atomic store with the work (plain save, explicit
/// transaction, ambient join), dispatch after commit, retry/backoff/Dead, crash survival, unknown types, and the
/// per-consumer processed record that makes redelivery safe.
/// </summary>
public sealed class DomainEventOutboxTests(PostgresFixture fixture) : IClassFixture<PostgresFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public void Serializer_RoundTripsTypedIdsFlagsAndIdentity()
    {
        var at = new DateTimeOffset(2026, 12, 11, 0, 0, 0, TimeSpan.Zero);
        var original = new SampleEvent(new SampleId(Guid.NewGuid()), SampleFlags.Alpha | SampleFlags.Beta, "note", at);
        var (eventType, payload) = DomainEventSerializer.Serialize(original);

        Assert.Contains(nameof(SampleEvent), eventType, StringComparison.Ordinal);
        Assert.Contains("Alpha", payload, StringComparison.Ordinal);

        var entry = DomainEventOutboxEntry.From(original, at);
        var restored = Assert.IsType<SampleEvent>(DomainEventSerializer.TryDeserialize(entry, out var error));
        Assert.Null(error);
        Assert.Equal(original.EventId, restored.EventId);
        Assert.Equal(original.OccurredOnUtc, restored.OccurredOnUtc);
        Assert.Equal(original.SampleId, restored.SampleId);
        Assert.Equal(original.Flags, restored.Flags);
        Assert.Equal(original.Note, restored.Note);
    }

    [Fact]
    public async Task PlainSave_StoresEventAtomically_ThenDispatcherDeliversAfterCommit()
    {
        var handler = new RecordingHandler();
        await using var provider = await BuildProviderAsync(services =>
            services.AddSingleton<IDomainEventHandler<ProductPublished>>(handler));
        var product = new Product(Guid.NewGuid(), "outbox-plain");
        product.Publish(ClockOf(provider).Now);

        await using (var scope = provider.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
            db.Products.Add(product);
            await db.SaveChangesAsync(Ct);
        }

        Assert.Empty(handler.Received);
        var row = await SingleRowAsync(provider);
        Assert.Equal(DomainEventOutboxStatus.Pending, row.Status);
        Assert.Equal(0, row.Attempts);

        Assert.Equal(1, await DispatchAsync(provider));

        var received = Assert.Single(handler.Received);
        Assert.Equal(product.Id, received.ProductId);
        Assert.Equal(row.Id, received.EventId);
        row = await SingleRowAsync(provider);
        Assert.Equal(DomainEventOutboxStatus.Dispatched, row.Status);
        Assert.NotNull(row.DispatchedAtUtc);

        await using var verifyScope = provider.CreateAsyncScope();
        var platform = verifyScope.ServiceProvider.GetRequiredService<PlatformSettingsDbContext>();
        var processed = await platform.DomainEventProcessed.SingleAsync(Ct);
        Assert.Equal(typeof(RecordingHandler).FullName, processed.Consumer);
        Assert.Equal(row.Id, processed.EventId);
    }

    [Fact]
    public async Task ExplicitTransaction_Rollback_StoresNothing_AndDispatchesNothing()
    {
        var handler = new RecordingHandler();
        await using var provider = await BuildProviderAsync(services =>
            services.AddSingleton<IDomainEventHandler<ProductPublished>>(handler));

        await using (var scope = provider.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
            var result = await db.ExecuteInTransactionAsync(async ct =>
            {
                var product = new Product(Guid.NewGuid(), "outbox-rollback");
                product.Publish(ClockOf(provider).Now);
                db.Products.Add(product);
                await db.SaveChangesAsync(ct);
                return Result.Failure(new Error(SharedKernelErrorCodes.General.Unexpected));
            }, cancellationToken: Ct);
            Assert.True(result.IsFailure);
        }

        await using (var scope = provider.CreateAsyncScope())
        {
            var platform = scope.ServiceProvider.GetRequiredService<PlatformSettingsDbContext>();
            Assert.Equal(0, await platform.DomainEventOutbox.CountAsync(Ct));
            var catalog = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
            Assert.False(await catalog.Products.AnyAsync(p => p.Name == "outbox-rollback", Ct));
        }

        Assert.Equal(0, await DispatchAsync(provider));
        Assert.Empty(handler.Received);
    }

    [Fact]
    public async Task AmbientJoiningContext_EventCommitsAndRollsBackWithTheOwnerTransaction()
    {
        var handler = new RecordingHandler();
        await using var provider = await BuildProviderAsync(services =>
            services.AddSingleton<IDomainEventHandler<ProductPublished>>(handler));

        // Rollback: the joining context's product and its outbox row disappear with the owner's transaction.
        await using (var scope = provider.CreateAsyncScope())
        {
            var catalog = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
            var joining = scope.ServiceProvider.GetRequiredService<JoiningCatalogDbContext>();
            var result = await catalog.ExecuteInTransactionAsync(async ct =>
            {
                var product = new Product(Guid.NewGuid(), "outbox-ambient-rollback");
                product.Publish(ClockOf(provider).Now);
                joining.Products.Add(product);
                await joining.SaveChangesAsync(ct);
                return Result.Failure(new Error(SharedKernelErrorCodes.General.Unexpected));
            }, cancellationToken: Ct);
            Assert.True(result.IsFailure);
        }

        Assert.Equal(0, await DispatchAsync(provider));
        Assert.Empty(handler.Received);

        // Commit: the row survives and is delivered.
        await using (var scope = provider.CreateAsyncScope())
        {
            var catalog = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
            var joining = scope.ServiceProvider.GetRequiredService<JoiningCatalogDbContext>();
            var result = await catalog.ExecuteInTransactionAsync(async ct =>
            {
                var product = new Product(Guid.NewGuid(), "outbox-ambient-commit");
                product.Publish(ClockOf(provider).Now);
                joining.Products.Add(product);
                await joining.SaveChangesAsync(ct);
                return Result.Success();
            }, cancellationToken: Ct);
            Assert.True(result.IsSuccess);
        }

        Assert.Equal(1, await DispatchAsync(provider));
        Assert.Single(handler.Received);
    }

    [Fact]
    public async Task StoredEvent_SurvivesUntilADispatcherStartsLater()
    {
        // Crash simulation: the producing process commits and dies before any dispatch; a new provider
        // (new process) on the same database still delivers the stored event.
        await using (var producer = await BuildProviderAsync(_ => { }))
        {
            await using var scope = producer.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
            var product = new Product(Guid.NewGuid(), "outbox-crash");
            product.Publish(ClockOf(producer).Now);
            db.Products.Add(product);
            await db.SaveChangesAsync(Ct);
        }

        var handler = new RecordingHandler();
        await using var restarted = await BuildProviderAsync(
            services => services.AddSingleton<IDomainEventHandler<ProductPublished>>(handler),
            clearOutbox: false);

        Assert.Equal(1, await DispatchAsync(restarted));
        Assert.Single(handler.Received);
    }

    [Fact]
    public async Task FailingConsumer_IsRetriedWithBackoff_ThenSucceeds_WithoutReinvokingSucceededConsumers()
    {
        var flaky = new FlakyHandler { FailuresBeforeSuccess = 1 };
        var second = new SecondRecordingHandler();
        await using var provider = await BuildProviderAsync(services =>
        {
            services.AddSingleton<IDomainEventHandler<ProductPublished>>(flaky);
            services.AddSingleton<IDomainEventHandler<ProductPublished>>(second);
        });
        await SaveProductAsync(provider, "outbox-retry");

        Assert.Equal(1, await DispatchAsync(provider));
        Assert.Equal(1, flaky.Invocations);
        Assert.Equal(1, second.Invocations);
        var row = await SingleRowAsync(provider);
        Assert.Equal(DomainEventOutboxStatus.Pending, row.Status);
        Assert.Equal(1, row.Attempts);
        Assert.Contains("consumer is down", row.LastError, StringComparison.Ordinal);

        // Not due yet: backoff keeps it out of the next round.
        Assert.Equal(0, await DispatchAsync(provider));

        ClockOf(provider).Now = ClockOf(provider).Now.AddMinutes(1);
        Assert.Equal(1, await DispatchAsync(provider));
        Assert.Equal(2, flaky.Invocations);
        Assert.Single(flaky.Received);

        // The consumer that already succeeded was recorded and is not invoked again.
        Assert.Equal(1, second.Invocations);
        row = await SingleRowAsync(provider);
        Assert.Equal(DomainEventOutboxStatus.Dispatched, row.Status);
    }

    [Fact]
    public async Task AlwaysFailingConsumer_GoesDeadAfterMaxAttempts_AndIsNotClaimedAgain()
    {
        var flaky = new FlakyHandler { FailuresBeforeSuccess = int.MaxValue };
        await using var provider = await BuildProviderAsync(services =>
            services.AddSingleton<IDomainEventHandler<ProductPublished>>(flaky));
        await SaveProductAsync(provider, "outbox-dead");

        for (var round = 0; round < DomainEventOutboxEntry.MaxAttempts; round++)
        {
            Assert.Equal(1, await DispatchAsync(provider));
            ClockOf(provider).Now = ClockOf(provider).Now.AddHours(1);
        }

        var row = await SingleRowAsync(provider);
        Assert.Equal(DomainEventOutboxStatus.Dead, row.Status);
        Assert.Equal(DomainEventOutboxEntry.MaxAttempts, row.Attempts);
        Assert.Equal(DomainEventOutboxEntry.MaxAttempts, flaky.Invocations);
        Assert.Equal(0, await DispatchAsync(provider));
    }

    [Fact]
    public async Task UnknownEventType_RetriesThenDies_WithoutStoppingOtherEvents()
    {
        var handler = new RecordingHandler();
        await using var provider = await BuildProviderAsync(services =>
            services.AddSingleton<IDomainEventHandler<ProductPublished>>(handler));
        var now = ClockOf(provider).Now;

        await using (var scope = provider.CreateAsyncScope())
        {
            var platform = scope.ServiceProvider.GetRequiredService<PlatformSettingsDbContext>();
            var payload = "{}";
            await platform.Database.ExecuteSqlAsync(
                $"""
                INSERT INTO platform.domain_event_outbox
                    (id, event_type, payload, occurred_on_utc, created_at_utc, status, attempts, next_attempt_at_utc)
                VALUES ({Guid.NewGuid()}, 'No.Such.Event, NoSuchAssembly', {payload}::jsonb, {now}, {now}, 'Pending', 0, {now})
                """,
                Ct);
        }

        await SaveProductAsync(provider, "outbox-known-after-unknown");

        // Both rows are claimed; the unknown one fails its round, the known one is still delivered.
        Assert.Equal(2, await DispatchAsync(provider));
        Assert.Single(handler.Received);

        for (var round = 1; round < DomainEventOutboxEntry.MaxAttempts; round++)
        {
            ClockOf(provider).Now = ClockOf(provider).Now.AddHours(1);
            Assert.Equal(1, await DispatchAsync(provider));
        }

        await using var verifyScope = provider.CreateAsyncScope();
        var verify = verifyScope.ServiceProvider.GetRequiredService<PlatformSettingsDbContext>();
        var unknown = await verify.DomainEventOutbox.SingleAsync(e => e.EventType.Contains("No.Such"), Ct);
        Assert.Equal(DomainEventOutboxStatus.Dead, unknown.Status);
        Assert.Contains("Unknown domain event type", unknown.LastError, StringComparison.Ordinal);
    }

    [Fact]
    public async Task EventWithNoRegisteredConsumer_IsDispatchedToNobody()
    {
        await using var provider = await BuildProviderAsync(_ => { });
        await SaveProductAsync(provider, "outbox-no-consumer");

        Assert.Equal(1, await DispatchAsync(provider));
        var row = await SingleRowAsync(provider);
        Assert.Equal(DomainEventOutboxStatus.Dispatched, row.Status);
    }

    [Fact]
    public async Task IdempotencyHelper_ProcessedRecordCommitsAndRollsBackWithTheConsumerWork()
    {
        await using var provider = await BuildProviderAsync(_ => { });
        var eventId = Guid.NewGuid();
        var consumer = typeof(FlakyHandler).FullName!;
        var counterId = Guid.NewGuid();

        // Rolled back together: neither the work nor the processed record survives.
        await using (var scope = provider.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
            var idempotency = scope.ServiceProvider.GetRequiredService<IDomainEventIdempotency>();
            Assert.False(await idempotency.HasProcessedAsync(db, consumer, eventId, Ct));
            var result = await db.ExecuteInTransactionAsync(async ct =>
            {
                db.Counters.Add(new Counter(counterId));
                idempotency.MarkProcessed(db, consumer, eventId);
                await db.SaveChangesAsync(ct);
                return Result.Failure(new Error(SharedKernelErrorCodes.General.Unexpected));
            }, cancellationToken: Ct);
            Assert.True(result.IsFailure);
        }

        await using (var scope = provider.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
            var idempotency = scope.ServiceProvider.GetRequiredService<IDomainEventIdempotency>();
            Assert.False(await idempotency.HasProcessedAsync(db, consumer, eventId, Ct));
            Assert.False(await db.Counters.AnyAsync(c => c.Id == counterId, Ct));

            // Committed together: a redelivery sees the record and skips the work.
            db.Counters.Add(new Counter(counterId));
            idempotency.MarkProcessed(db, consumer, eventId);
            await db.SaveChangesAsync(Ct);
        }

        await using (var scope = provider.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
            var idempotency = scope.ServiceProvider.GetRequiredService<IDomainEventIdempotency>();
            Assert.True(await idempotency.HasProcessedAsync(db, consumer, eventId, Ct));
            Assert.Equal(1, await db.Counters.CountAsync(c => c.Id == counterId, Ct));
        }
    }

    private static FixedTimeProvider ClockOf(ServiceProvider provider) =>
        (FixedTimeProvider)provider.GetRequiredService<TimeProvider>();

    private static async Task<int> DispatchAsync(ServiceProvider provider)
    {
        await using var scope = provider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<DomainEventOutboxDispatcher>().DispatchOnceAsync(Ct);
    }

    private static async Task<DomainEventOutboxEntry> SingleRowAsync(ServiceProvider provider)
    {
        await using var scope = provider.CreateAsyncScope();
        var platform = scope.ServiceProvider.GetRequiredService<PlatformSettingsDbContext>();
        return await platform.DomainEventOutbox.AsNoTracking().SingleAsync(Ct);
    }

    private static async Task SaveProductAsync(ServiceProvider provider, string name)
    {
        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
        var product = new Product(Guid.NewGuid(), name);
        product.Publish(ClockOf(provider).Now);
        db.Products.Add(product);
        await db.SaveChangesAsync(Ct);
    }

    private async Task<ServiceProvider> BuildProviderAsync(Action<IServiceCollection> configure, bool clearOutbox = true)
    {
        if (fixture.SkipReason is not null)
        {
            Assert.Skip(fixture.SkipReason);
        }

        var clock = new FixedTimeProvider(new DateTimeOffset(2026, 12, 11, 0, 0, 0, TimeSpan.Zero));
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<TimeProvider>(clock);
        services.AddScoped<ICurrentUser, TestCurrentUser>();
        configure(services);
        services.AddModuleDbContext<CatalogDbContext>(fixture.ConnectionString!, CatalogDbContext.SchemaName);
        services.AddModuleDbContext<JoiningCatalogDbContext>(fixture.ConnectionString!, JoiningCatalogDbContext.SchemaName);
        services.AddModuleDbContext<PlatformSettingsDbContext>(fixture.ConnectionString!, PlatformSettingsDbContext.SchemaName);
        services.AddDomainEventOutbox();
        var provider = services.BuildServiceProvider(validateScopes: true);

        await using var scope = provider.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<CatalogDbContext>().Database.EnsureCreatedAsync(Ct);
        await CreateTablesAsync(scope.ServiceProvider.GetRequiredService<JoiningCatalogDbContext>());
        await CreateTablesAsync(scope.ServiceProvider.GetRequiredService<PlatformSettingsDbContext>());

        if (clearOutbox)
        {
            // Tests of this class share one container: start each from an empty outbox.
            var platform = scope.ServiceProvider.GetRequiredService<PlatformSettingsDbContext>();
            await platform.Database.ExecuteSqlRawAsync(
                "DELETE FROM platform.domain_event_processed; DELETE FROM platform.domain_event_outbox;", Ct);
        }

        return provider;
    }

    private static async Task CreateTablesAsync(DbContext context)
    {
        try
        {
            await context.GetService<IRelationalDatabaseCreator>().CreateTablesAsync(Ct);
        }
        catch (PostgresException exception) when (exception.SqlState is PostgresErrorCodes.DuplicateTable or PostgresErrorCodes.DuplicateSchema)
        {
            // Another test of this class created them already.
        }
    }
}
