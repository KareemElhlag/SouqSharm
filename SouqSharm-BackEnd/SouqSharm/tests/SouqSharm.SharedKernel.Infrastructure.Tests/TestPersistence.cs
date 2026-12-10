using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Infrastructure;
using SouqSharm.SharedKernel.Infrastructure.Events;
using SouqSharm.SharedKernel.Infrastructure.Persistence;
using SouqSharm.SharedKernel.Primitives;

namespace SouqSharm.SharedKernel.Infrastructure.Tests;

internal sealed class Product : AggregateRoot<Guid>, IAuditable, ISoftDeletable
{
    public Product(Guid id, string name)
        : base(id)
    {
        Name = name;
    }

    private Product()
    {
        Name = string.Empty;
    }

    public string Name { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? ModifiedAtUtc { get; private set; }

    public Guid? ModifiedBy { get; private set; }

    public bool IsDeleted { get; private set; }

    public DateTimeOffset? DeletedAtUtc { get; private set; }

    public void Rename(string name) => Name = name;

    public void Publish(DateTimeOffset at) => Raise(new ProductPublished(Id, at));

    public void PublishWithId(Guid eventId, DateTimeOffset at) =>
        Raise(new ProductPublished(Id, at) { EventId = eventId });
}

internal sealed record ProductPublished(Guid ProductId, DateTimeOffset At) : DomainEvent(At);

/// <summary>A hot row for the concurrency tests: read, add one, save.</summary>
internal sealed class Counter : AggregateRoot<Guid>
{
    public Counter(Guid id)
        : base(id)
    {
    }

    private Counter()
    {
    }

    public int Value { get; private set; }

    public void Increment() => Value++;
}

internal sealed class TestDbContext(DbContextOptions<TestDbContext> options) : DbContext(options)
{
    public DbSet<Product> Products => Set<Product>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Product>(product =>
        {
            product.HasKey(p => p.Id);
            product.Ignore(p => p.DomainEvents);
            // SQLite cannot compare DateTimeOffset natively; store as text for the tests.
            product.Property(p => p.CreatedAtUtc).HasConversion<string>();
            product.Property(p => p.ModifiedAtUtc).HasConversion<string>();
            product.Property(p => p.DeletedAtUtc).HasConversion<string>();
        });

        // The domain-event outbox, owned here (SQLite has no schemas, so no schema name).
        modelBuilder.ApplyDomainEventOutbox(ownsTables: true, schema: null);
        modelBuilder.ApplySoftDeleteQueryFilters();
    }
}

internal sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
{
    public DateTimeOffset Now { get; set; } = now;

    public override DateTimeOffset GetUtcNow() => Now;
}

internal sealed class TestCurrentUser : ICurrentUser
{
    public Guid? UserId { get; } = Guid.Parse("11111111-1111-1111-1111-111111111111");

    public bool IsAuthenticated => true;

    public LanguageCode PreferredLanguage => LanguageCode.English;
}

internal sealed class RecordingHandler : IDomainEventHandler<ProductPublished>
{
    public List<ProductPublished> Received { get; } = [];

    public Task HandleAsync(ProductPublished domainEvent, CancellationToken cancellationToken)
    {
        Received.Add(domainEvent);
        return Task.CompletedTask;
    }
}

/// <summary>Real SQLite in-memory database wired exactly like a module would wire its DbContext.</summary>
internal sealed class TestHost : IAsyncDisposable
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly ServiceProvider _root;

    public TestHost()
    {
        _connection.Open();

        var services = new ServiceCollection();
        services.AddSingleton<TimeProvider>(Clock);
        services.AddScoped<ICurrentUser, TestCurrentUser>();
        services.AddSingleton(Handler);
        services.AddSingleton<IDomainEventHandler<ProductPublished>>(Handler);
        services.AddSharedKernelInfrastructure();
        services.AddDbContext<TestDbContext>((sp, options) => options
            .UseSqlite(_connection)
            .AddSharedKernelInterceptors(sp));

        _root = services.BuildServiceProvider(validateScopes: true);

        using var scope = _root.CreateScope();
        scope.ServiceProvider.GetRequiredService<TestDbContext>().Database.EnsureCreated();
    }

    public FixedTimeProvider Clock { get; } = new(new DateTimeOffset(2026, 11, 28, 10, 0, 0, TimeSpan.Zero));

    public RecordingHandler Handler { get; } = new();

    /// <summary>A fresh scope = a fresh DbContext, like a new HTTP request.</summary>
    public AsyncServiceScope NewScope(out TestDbContext db)
    {
        var scope = _root.CreateAsyncScope();
        db = scope.ServiceProvider.GetRequiredService<TestDbContext>();
        return scope;
    }

    public async ValueTask DisposeAsync()
    {
        await _root.DisposeAsync();
        await _connection.DisposeAsync();
    }
}
