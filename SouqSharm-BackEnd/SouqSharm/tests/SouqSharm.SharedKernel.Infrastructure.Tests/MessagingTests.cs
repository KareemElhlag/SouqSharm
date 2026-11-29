using Microsoft.Extensions.DependencyInjection;
using SouqSharm.SharedKernel.Infrastructure.Messaging;
using SouqSharm.SharedKernel.Messaging;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.SharedKernel.Infrastructure.Tests;

public sealed record PingCommand(string Name) : ICommand<string>;

public sealed record FailingCommand : ICommand;

public sealed record CountQuery(int Max) : IQuery<int>;

internal sealed class PingHandler : ICommandHandler<PingCommand, string>
{
    public Task<Result<string>> HandleAsync(PingCommand command, CancellationToken cancellationToken) =>
        Task.FromResult(Result.Success($"pong {command.Name}"));
}

internal sealed class FailingHandler : ICommandHandler<FailingCommand>
{
    public Task<Result> HandleAsync(FailingCommand command, CancellationToken cancellationToken) =>
        Task.FromResult(Result.Failure(new Error("TEST.Command.Failed")));
}

internal sealed class CountHandler : IQueryHandler<CountQuery, int>
{
    public Task<Result<int>> HandleAsync(CountQuery query, CancellationToken cancellationToken) =>
        Task.FromResult(Result.Success(query.Max));
}

public sealed class MessagingTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static ServiceProvider BuildProvider()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddHandlersFromAssembly(typeof(MessagingTests).Assembly);
        return services.BuildServiceProvider(validateScopes: true);
    }

    [Fact]
    public async Task Handlers_AreRegistered_AndWrappedByLoggingDecorator()
    {
        await using var provider = BuildProvider();
        await using var scope = provider.CreateAsyncScope();

        var ping = scope.ServiceProvider.GetRequiredService<ICommandHandler<PingCommand, string>>();
        var count = scope.ServiceProvider.GetRequiredService<IQueryHandler<CountQuery, int>>();

        Assert.StartsWith("LoggingCommandHandler", ping.GetType().Name, StringComparison.Ordinal);
        Assert.Equal("pong souq", (await ping.HandleAsync(new PingCommand("souq"), Ct)).Value);
        Assert.Equal(7, (await count.HandleAsync(new CountQuery(7), Ct)).Value);
    }

    [Fact]
    public async Task Failures_PassThroughTheDecorator_Unchanged()
    {
        await using var provider = BuildProvider();
        await using var scope = provider.CreateAsyncScope();

        var handler = scope.ServiceProvider.GetRequiredService<ICommandHandler<FailingCommand>>();
        var result = await handler.HandleAsync(new FailingCommand(), Ct);

        Assert.Equal("TEST.Command.Failed", result.Error.Code);
    }

    [Fact]
    public void RegisteringTheSameAssemblyTwice_IsRejected()
    {
        var services = new ServiceCollection();
        services.AddHandlersFromAssembly(typeof(MessagingTests).Assembly);

        Assert.Throws<InvalidOperationException>(() => services.AddHandlersFromAssembly(typeof(MessagingTests).Assembly));
    }
}
