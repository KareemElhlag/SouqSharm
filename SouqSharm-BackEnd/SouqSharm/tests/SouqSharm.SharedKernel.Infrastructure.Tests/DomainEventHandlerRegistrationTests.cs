using Microsoft.Extensions.DependencyInjection;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Infrastructure;
using SouqSharm.SharedKernel.Infrastructure.Messaging;

namespace SouqSharm.SharedKernel.Infrastructure.Tests;

public sealed record RegisteredDomainEvent(DateTimeOffset At) : DomainEvent(At);

public sealed record UnconsumedDomainEvent(DateTimeOffset At) : DomainEvent(At);

internal sealed class DomainEventCallRecorder
{
    public List<string> Calls { get; } = [];
}

internal sealed class FirstRegisteredDomainEventHandler(DomainEventCallRecorder recorder)
    : IDomainEventHandler<RegisteredDomainEvent>
{
    public Task HandleAsync(RegisteredDomainEvent domainEvent, CancellationToken cancellationToken)
    {
        recorder.Calls.Add("first");
        return Task.CompletedTask;
    }
}

internal sealed class SecondRegisteredDomainEventHandler(DomainEventCallRecorder recorder)
    : IDomainEventHandler<RegisteredDomainEvent>
{
    public Task HandleAsync(RegisteredDomainEvent domainEvent, CancellationToken cancellationToken)
    {
        recorder.Calls.Add("second");
        return Task.CompletedTask;
    }
}

public sealed class DomainEventHandlerRegistrationTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static ServiceProvider BuildProvider(DomainEventCallRecorder recorder)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(recorder);
        services.AddHandlersFromAssembly(typeof(DomainEventHandlerRegistrationTests).Assembly);
        services.AddSharedKernelInfrastructure();
        return services.BuildServiceProvider(validateScopes: true);
    }

    [Fact]
    public async Task DomainEventHandlers_AreDiscovered_AndAllRunInOrder()
    {
        var recorder = new DomainEventCallRecorder();
        await using var provider = BuildProvider(recorder);
        await using var scope = provider.CreateAsyncScope();

        var handlers = scope.ServiceProvider
            .GetServices<IDomainEventHandler<RegisteredDomainEvent>>()
            .ToList();
        var dispatcher = scope.ServiceProvider.GetRequiredService<IDomainEventDispatcher>();

        await dispatcher.DispatchAsync(
            [new RegisteredDomainEvent(new DateTimeOffset(2026, 12, 10, 0, 0, 0, TimeSpan.Zero))],
            Ct);

        Assert.Equal(2, handlers.Count);
        Assert.All(
            handlers,
            handler => Assert.StartsWith(
                "LoggingDomainEventHandler",
                handler.GetType().Name,
                StringComparison.Ordinal));
        Assert.Equal(["first", "second"], recorder.Calls);
    }

    [Fact]
    public async Task DomainEventHandlers_AreScoped()
    {
        var recorder = new DomainEventCallRecorder();
        await using var provider = BuildProvider(recorder);
        await using var firstScope = provider.CreateAsyncScope();
        await using var secondScope = provider.CreateAsyncScope();

        var first = firstScope.ServiceProvider
            .GetServices<IDomainEventHandler<RegisteredDomainEvent>>()
            .First();
        var sameScope = firstScope.ServiceProvider
            .GetServices<IDomainEventHandler<RegisteredDomainEvent>>()
            .First();
        var otherScope = secondScope.ServiceProvider
            .GetServices<IDomainEventHandler<RegisteredDomainEvent>>()
            .First();

        Assert.Same(first, sameScope);
        Assert.NotSame(first, otherScope);
    }

    [Fact]
    public async Task DispatchingAnEventWithNoHandlers_DoesNothing()
    {
        var recorder = new DomainEventCallRecorder();
        await using var provider = BuildProvider(recorder);
        await using var scope = provider.CreateAsyncScope();
        var dispatcher = scope.ServiceProvider.GetRequiredService<IDomainEventDispatcher>();

        await dispatcher.DispatchAsync(
            [new UnconsumedDomainEvent(new DateTimeOffset(2026, 12, 10, 0, 0, 0, TimeSpan.Zero))],
            Ct);

        Assert.Empty(recorder.Calls);
    }
}
