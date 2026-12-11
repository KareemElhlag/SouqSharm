using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;
using SouqSharm.SharedServices.Contracts.Notifications;
using SouqSharm.SharedServices.Contracts.Providers;
using SouqSharm.SharedServices.NotificationCenter.Application.Abstractions;
using SouqSharm.SharedServices.NotificationCenter.Application.Sending;
using SouqSharm.SharedServices.NotificationCenter.Domain.Outbox;
using SouqSharm.SharedServices.NotificationCenter.Infrastructure;
using SouqSharm.SharedServices.NotificationCenter.Infrastructure.Persistence;
using SouqSharm.SharedServices.NotificationCenter.Infrastructure.Sending;
using Testcontainers.PostgreSql;

namespace SouqSharm.SharedServices.NotificationCenter.Tests;

/// <summary>The durable outbox on real PostgreSQL: send, retry, give up, expire, never twice (review finding H3).</summary>
public sealed class OutboxDispatcherTests(OutboxDatabaseFixture fixture) : IClassFixture<OutboxDatabaseFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task QueuedCode_IsSent_AndTheSecretIsWipedFromTheTable()
    {
        var to = Recipient();
        await QueueAsync(to, new OutgoingMessageOptions(ContainsSecret: true));

        await Dispatcher().DispatchBatchAsync(Ct);

        Assert.Single(fixture.Email.SentTo(to));
        var row = await RowAsync(to);
        Assert.Equal(OutboxStatus.Sent, row.Status);
        Assert.Equal(OutboxMessage.WipedPayload, row.Payload);
        Assert.Equal(FakeEmailSender.ProviderName, row.Provider);
    }

    [Fact]
    public async Task ProviderFailure_IsRetriedLater_NotRightAway()
    {
        var to = Recipient(fail: true);
        await QueueAsync(to, OutgoingMessageOptions.Default);

        await Dispatcher().DispatchBatchAsync(Ct);
        await Dispatcher().DispatchBatchAsync(Ct);

        var row = await RowAsync(to);
        Assert.Equal(OutboxStatus.Pending, row.Status);
        Assert.Equal(1, row.Attempts);
        Assert.Equal("FAKE.Down", row.LastError);
        Assert.True(row.NextAttemptAtUtc > DateTimeOffset.UtcNow.AddSeconds(30));
    }

    [Fact]
    public async Task LastAttemptFailure_GivesUp()
    {
        var to = Recipient(fail: true);
        await QueueAsync(to, OutgoingMessageOptions.Default);

        await Dispatcher(maxAttempts: 1).DispatchBatchAsync(Ct);

        Assert.Equal(OutboxStatus.Dead, (await RowAsync(to)).Status);
    }

    [Fact]
    public async Task ExpiredCode_IsNotSent()
    {
        var to = Recipient();
        await QueueAsync(to, new OutgoingMessageOptions(ExpiresAtUtc: DateTimeOffset.UtcNow.AddMinutes(-1), ContainsSecret: true));

        await Dispatcher().DispatchBatchAsync(Ct);

        Assert.Empty(fixture.Email.SentTo(to));
        var row = await RowAsync(to);
        Assert.Equal(OutboxStatus.Expired, row.Status);
        Assert.Equal(OutboxMessage.WipedPayload, row.Payload);
    }

    [Fact]
    public async Task TwoDispatchers_AtTheSameTime_NeverSendTheSameMessageTwice()
    {
        var prefix = "parallel-" + Guid.NewGuid().ToString("N")[..8];
        for (var i = 0; i < 6; i++)
        {
            await QueueAsync($"{prefix}-{i}@example.com", OutgoingMessageOptions.Default);
        }

        fixture.Email.Delay = TimeSpan.FromMilliseconds(150);
        try
        {
            await Task.WhenAll(Dispatcher().DispatchBatchAsync(Ct), Dispatcher().DispatchBatchAsync(Ct));
        }
        finally
        {
            fixture.Email.Delay = TimeSpan.Zero;
        }

        for (var i = 0; i < 6; i++)
        {
            Assert.Single(fixture.Email.SentTo($"{prefix}-{i}@example.com"));
        }
    }

    private static string Recipient(bool fail = false) =>
        (fail ? FakeEmailSender.FailPrefix : "ok-") + Guid.NewGuid().ToString("N") + "@example.com";

    private OutboxDispatcher Dispatcher(int maxAttempts = 5)
    {
        var services = fixture.Services();
        return new OutboxDispatcher(
            services.GetRequiredService<IServiceScopeFactory>(),
            services.GetRequiredService<OutboxSignal>(),
            new OutboxSettings { MaxAttempts = maxAttempts },
            services.GetRequiredService<IProviderRegistry<IEmailSender>>(),
            NullLogger<OutboxDispatcher>.Instance);
    }

    private async Task QueueAsync(string to, OutgoingMessageOptions options)
    {
        await using var scope = fixture.Services().CreateAsyncScope();
        var queue = ActivatorUtilities.CreateInstance<OutboxMessageQueue>(scope.ServiceProvider);
        await queue.QueueEmailAsync(new EmailMessage(to, "Code", "<p>123456</p>", "123456"), options, Ct);
    }

    private async Task<OutboxMessage> RowAsync(string to)
    {
        await using var scope = fixture.Services().CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<NotificationCenterDbContext>()
            .OutboxMessages.AsNoTracking().SingleAsync(m => m.Recipient == to, Ct);
    }
}

public sealed class OutboxDatabaseFixture : IAsyncLifetime
{
    private PostgreSqlContainer? _container;
    private ServiceProvider? _services;

    public FakeEmailSender Email { get; } = new();

    public ServiceProvider Services()
    {
        if (_services is null)
        {
            Assert.Skip(SkipReason ?? "Database not available.");
        }

        return _services;
    }

    public string? SkipReason { get; private set; }

    public async ValueTask InitializeAsync()
    {
        try
        {
            _container = new PostgreSqlBuilder("postgres:18-alpine").Build();
            await _container.StartAsync();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            SkipReason = $"Docker/PostgreSQL is not available: {ex.GetType().Name}. Start Docker Desktop to run PostgreSQL tests.";
            return;
        }

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddScoped<ICurrentUser, SystemUser>();
        services.AddNotificationCenterPersistence(_container.GetConnectionString());
        services.AddSingleton<IRealtimeNotificationPusher, NullRealtimeNotificationPusher>();
        services.AddSingleton<IProviderRegistry<IEmailSender>>(new ProviderRegistry<IEmailSender>([Email], null));
        _services = services.BuildServiceProvider(validateScopes: true);

        await using var scope = _services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<NotificationCenterDbContext>().Database.EnsureCreatedAsync();
    }

    public async ValueTask DisposeAsync()
    {
        if (_services is not null)
        {
            await _services.DisposeAsync();
        }

        if (_container is not null)
        {
            await _container.DisposeAsync();
        }
    }

    private sealed class SystemUser : ICurrentUser
    {
        public Guid? UserId => null;

        public bool IsAuthenticated => false;

        public LanguageCode PreferredLanguage => LanguageCode.English;
    }
}

/// <summary>Records what it "sent"; recipients starting with <see cref="FailPrefix"/> fail.</summary>
public sealed class FakeEmailSender : IEmailSender
{
    public const string ProviderName = "fake";
    public const string FailPrefix = "fail-";

    private readonly ConcurrentBag<string> _sent = [];

    public string Name => ProviderName;

    public TimeSpan Delay { get; set; }

    public IReadOnlyList<string> SentTo(string recipient) => _sent.Where(r => r == recipient).ToList();

    public async Task<Result> SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);
        if (Delay > TimeSpan.Zero)
        {
            await Task.Delay(Delay, cancellationToken);
        }

        if (message.To.StartsWith(FailPrefix, StringComparison.Ordinal))
        {
            return Result.Failure(new Error("FAKE.Down"));
        }

        _sent.Add(message.To);
        return Result.Success();
    }
}
