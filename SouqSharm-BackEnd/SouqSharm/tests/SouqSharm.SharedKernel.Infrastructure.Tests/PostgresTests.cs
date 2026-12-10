using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using SouqSharm.SharedKernel.Abstractions;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using SouqSharm.SharedKernel.Infrastructure.Events;
using SouqSharm.SharedKernel.Infrastructure.Persistence;
using SouqSharm.SharedKernel.Infrastructure.Settings;
using SouqSharm.SharedKernel.Paging;
using Testcontainers.PostgreSql;

namespace SouqSharm.SharedKernel.Infrastructure.Tests;

/// <summary>Starts a real PostgreSQL 18 container once for the test class. Needs Docker running.</summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    private PostgreSqlContainer? _container;

    public string? ConnectionString { get; private set; }

    public string? SkipReason { get; private set; }

    public async ValueTask InitializeAsync()
    {
        try
        {
            _container = new PostgreSqlBuilder("postgres:18-alpine").Build();
            await _container.StartAsync();
            ConnectionString = _container.GetConnectionString();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            SkipReason = $"Docker/PostgreSQL is not available: {ex.GetType().Name}. Start Docker Desktop to run PostgreSQL tests.";
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_container is not null)
        {
            await _container.DisposeAsync();
        }
    }
}

internal sealed class CatalogDbContext(DbContextOptions<CatalogDbContext> options) : ModuleDbContext(options)
{
    public const string SchemaName = "catalog_test";

    public DbSet<Product> Products => Set<Product>();

    public DbSet<Counter> Counters => Set<Counter>();

    protected override string Schema => SchemaName;

    protected override void ConfigureModel(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Product>(product =>
        {
            product.HasKey(p => p.Id);
            product.Ignore(p => p.DomainEvents);
        });
        modelBuilder.Entity<Counter>(counter =>
        {
            counter.HasKey(c => c.Id);
            counter.Ignore(c => c.DomainEvents);
        });
    }
}

/// <summary>
/// Same guarantees as the SQLite tests, but on the real target database through AddModuleDbContext:
/// schema per module, timestamptz audit columns, soft delete, events, paging, health check.
/// </summary>
public sealed class PostgresTests(PostgresFixture fixture) : IClassFixture<PostgresFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ModuleDbContext_WorksEndToEnd_OnPostgres()
    {
        await using var provider = BuildProvider(out var clock, out var handler);

        await using (var scope = provider.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
            await db.Database.EnsureCreatedAsync(Ct);
            await CreatePlatformTablesAsync(scope.ServiceProvider);

            var tables = await db.Database
                .SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM information_schema.tables WHERE table_schema = {CatalogDbContext.SchemaName}")
                .SingleAsync(Ct);
            Assert.Equal(2, tables); // products + counters (the concurrency tests' hot row)

            for (var i = 1; i <= 3; i++)
            {
                var product = new Product(Guid.NewGuid(), $"P{i}");
                product.Publish(clock.Now);
                db.Products.Add(product);
            }

            await db.SaveChangesAsync(Ct);
        }

        // Stored, not dispatched from memory; the dispatcher delivers after commit.
        Assert.Empty(handler.Received);
        await using (var scope = provider.CreateAsyncScope())
        {
            var claimed = await scope.ServiceProvider.GetRequiredService<DomainEventOutboxDispatcher>().DispatchOnceAsync(Ct);
            Assert.Equal(3, claimed);
        }

        Assert.Equal(3, handler.Received.Count);

        await using (var scope = provider.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
            db.Products.Remove(await db.Products.SingleAsync(p => p.Name == "P2", Ct));
            await db.SaveChangesAsync(Ct);
        }

        await using (var scope = provider.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
            var sort = new SortMap<Product>().Add("name", p => p.Name);
            var page = await sort.Apply(db.Products, "-name").Value.ToPagedListAsync(new PageRequest(1, 10), Ct);

            Assert.Equal(new[] { "P3", "P1" }, page.Items.Select(p => p.Name));
            Assert.All(page.Items, p => Assert.Equal(clock.Now, p.CreatedAtUtc));

            var deleted = await db.Products.IgnoreQueryFilters().SingleAsync(p => p.Name == "P2", Ct);
            Assert.True(deleted.IsDeleted);
        }

        var health = await provider.GetRequiredService<HealthCheckService>().CheckHealthAsync(Ct);
        Assert.Equal(HealthStatus.Healthy, health.Status);
        Assert.Contains($"db-{CatalogDbContext.SchemaName}", health.Entries.Keys);
    }

    internal static async Task CreatePlatformTablesAsync(IServiceProvider services)
    {
        try
        {
            await services.GetRequiredService<PlatformSettingsDbContext>()
                .GetService<IRelationalDatabaseCreator>()
                .CreateTablesAsync(TestContext.Current.CancellationToken);
        }
        catch (PostgresException exception) when (exception.SqlState is PostgresErrorCodes.DuplicateTable or PostgresErrorCodes.DuplicateSchema)
        {
            // Another test of this class created them already.
        }
    }

    private ServiceProvider BuildProvider(out FixedTimeProvider clock, out RecordingHandler handler)
    {
        if (fixture.SkipReason is not null)
        {
            Assert.Skip(fixture.SkipReason);
        }

        clock = new FixedTimeProvider(new DateTimeOffset(2026, 11, 28, 10, 0, 0, TimeSpan.Zero));
        handler = new RecordingHandler();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<TimeProvider>(clock);
        services.AddScoped<ICurrentUser, TestCurrentUser>();
        services.AddSingleton<IDomainEventHandler<ProductPublished>>(handler);
        services.AddModuleDbContext<CatalogDbContext>(fixture.ConnectionString!, CatalogDbContext.SchemaName);
        services.AddModuleDbContext<PlatformSettingsDbContext>(fixture.ConnectionString!, PlatformSettingsDbContext.SchemaName);
        services.AddDomainEventOutbox();
        return services.BuildServiceProvider(validateScopes: true);
    }
}
