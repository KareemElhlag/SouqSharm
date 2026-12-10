using Microsoft.Extensions.DependencyInjection;
using SouqSharm.SharedKernel.Infrastructure.Messaging;
using SouqSharm.SharedKernel.Messaging;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.SharedKernel.Infrastructure.Tests;

public sealed record ValidatedCommand(string Name) : ICommand<string>;

public sealed record ValidatedQuery(int Max) : IQuery<int>;

internal sealed class ValidationTracker
{
    public int HandlerRuns { get; set; }
}

internal sealed class ValidatedCommandHandler(ValidationTracker tracker)
    : ICommandHandler<ValidatedCommand, string>
{
    public Task<Result<string>> HandleAsync(ValidatedCommand command, CancellationToken cancellationToken)
    {
        tracker.HandlerRuns++;
        return Task.FromResult(Result.Success($"hello {command.Name}"));
    }
}

internal sealed class ValidatedQueryHandler(ValidationTracker tracker)
    : IQueryHandler<ValidatedQuery, int>
{
    public Task<Result<int>> HandleAsync(ValidatedQuery query, CancellationToken cancellationToken)
    {
        tracker.HandlerRuns++;
        return Task.FromResult(Result.Success(query.Max));
    }
}

internal sealed class ValidatedCommandValidator : IMessageValidator<ValidatedCommand>
{
    public Task<Result> ValidateAsync(ValidatedCommand message, CancellationToken cancellationToken) =>
        Task.FromResult(string.IsNullOrWhiteSpace(message.Name)
            ? Result.Failure(new ValidationError([new Error("VAL.Required").ForField("name")]))
            : Result.Success());
}

internal sealed class ValidatedQueryValidator : IMessageValidator<ValidatedQuery>
{
    public Task<Result> ValidateAsync(ValidatedQuery message, CancellationToken cancellationToken) =>
        Task.FromResult(message.Max <= 0
            ? Result.Failure(new Error("VAL.GreaterThan").ForField("max"))
            : Result.Success());
}

public sealed class ValidationBehaviorTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static ServiceProvider BuildProvider(ValidationTracker tracker)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(tracker);
        services.AddScoped<IMessageValidator<ValidatedCommand>, ValidatedCommandValidator>();
        services.AddScoped<IMessageValidator<ValidatedQuery>, ValidatedQueryValidator>();
        services.AddHandlersFromAssembly(typeof(ValidationBehaviorTests).Assembly);
        return services.BuildServiceProvider(validateScopes: true);
    }

    [Fact]
    public async Task InvalidCommand_FailsWithValidationError_AndHandlerNeverRuns()
    {
        var tracker = new ValidationTracker();
        await using var provider = BuildProvider(tracker);
        await using var scope = provider.CreateAsyncScope();
        var handler = scope.ServiceProvider.GetRequiredService<ICommandHandler<ValidatedCommand, string>>();

        var result = await handler.HandleAsync(new ValidatedCommand(""), Ct);

        Assert.True(result.IsFailure);
        var validation = Assert.IsType<ValidationError>(result.Error);
        Assert.Equal("name", Assert.Single(validation.Errors).Field);
        Assert.Equal(0, tracker.HandlerRuns);
    }

    [Fact]
    public async Task ValidCommand_PassesValidation_AndHandlerRuns()
    {
        var tracker = new ValidationTracker();
        await using var provider = BuildProvider(tracker);
        await using var scope = provider.CreateAsyncScope();
        var handler = scope.ServiceProvider.GetRequiredService<ICommandHandler<ValidatedCommand, string>>();

        var result = await handler.HandleAsync(new ValidatedCommand("souq"), Ct);

        Assert.Equal("hello souq", result.Value);
        Assert.Equal(1, tracker.HandlerRuns);
    }

    [Fact]
    public async Task InvalidQuery_FailsBeforeHandler()
    {
        var tracker = new ValidationTracker();
        await using var provider = BuildProvider(tracker);
        await using var scope = provider.CreateAsyncScope();
        var handler = scope.ServiceProvider.GetRequiredService<IQueryHandler<ValidatedQuery, int>>();

        var result = await handler.HandleAsync(new ValidatedQuery(0), Ct);

        Assert.True(result.IsFailure);
        Assert.IsType<ValidationError>(result.Error);
        Assert.Equal(0, tracker.HandlerRuns);
    }
}
