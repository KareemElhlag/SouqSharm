using System.Diagnostics;
using Microsoft.Extensions.Logging;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Infrastructure.Events;
using SouqSharm.SharedKernel.Messaging;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.SharedKernel.Infrastructure.Messaging;

// Decorators wrap every handler registered by AddHandlersFromAssembly.
// They log the message type, the outcome (error code on failure) and the duration — never the payload (PII).
// Exceptions are not caught here: they reach the global exception handler.

internal sealed class LoggingCommandHandler<TCommand>(
    ICommandHandler<TCommand> inner,
    ILogger<LoggingCommandHandler<TCommand>> logger) : ICommandHandler<TCommand>
    where TCommand : ICommand
{
    public async Task<Result> HandleAsync(TCommand command, CancellationToken cancellationToken)
    {
        var start = Stopwatch.GetTimestamp();
        var result = await inner.HandleAsync(command, cancellationToken).ConfigureAwait(false);
        HandlerLog.Completed(logger, typeof(TCommand).Name, result, Stopwatch.GetElapsedTime(start));
        return result;
    }
}

internal sealed class LoggingCommandHandler<TCommand, TResponse>(
    ICommandHandler<TCommand, TResponse> inner,
    ILogger<LoggingCommandHandler<TCommand, TResponse>> logger) : ICommandHandler<TCommand, TResponse>
    where TCommand : ICommand<TResponse>
{
    public async Task<Result<TResponse>> HandleAsync(TCommand command, CancellationToken cancellationToken)
    {
        var start = Stopwatch.GetTimestamp();
        var result = await inner.HandleAsync(command, cancellationToken).ConfigureAwait(false);
        HandlerLog.Completed(logger, typeof(TCommand).Name, result, Stopwatch.GetElapsedTime(start));
        return result;
    }
}

internal sealed class LoggingQueryHandler<TQuery, TResponse>(
    IQueryHandler<TQuery, TResponse> inner,
    ILogger<LoggingQueryHandler<TQuery, TResponse>> logger) : IQueryHandler<TQuery, TResponse>
    where TQuery : IQuery<TResponse>
{
    public async Task<Result<TResponse>> HandleAsync(TQuery query, CancellationToken cancellationToken)
    {
        var start = Stopwatch.GetTimestamp();
        var result = await inner.HandleAsync(query, cancellationToken).ConfigureAwait(false);
        HandlerLog.Completed(logger, typeof(TQuery).Name, result, Stopwatch.GetElapsedTime(start));
        return result;
    }
}

internal sealed class LoggingDomainEventHandler<TEvent>(
    IDomainEventHandler<TEvent> inner,
    ILogger<LoggingDomainEventHandler<TEvent>> logger) : IDomainEventHandler<TEvent>, IConsumerIdentity
    where TEvent : IDomainEvent
{
    /// <summary>The real consumer's identity for the outbox processed-events record (not this decorator).</summary>
    public string ConsumerName => inner.GetType().FullName ?? inner.GetType().Name;

    public async Task HandleAsync(TEvent domainEvent, CancellationToken cancellationToken)
    {
        var start = Stopwatch.GetTimestamp();
        try
        {
            await inner.HandleAsync(domainEvent, cancellationToken).ConfigureAwait(false);
            HandlerLog.Completed(logger, typeof(TEvent).Name, Stopwatch.GetElapsedTime(start));
        }
        catch (Exception exception)
        {
            HandlerLog.FailedWithException(logger, typeof(TEvent).Name, exception, Stopwatch.GetElapsedTime(start));
            throw;
        }
    }
}

internal static class HandlerLog
{
    private static readonly Action<ILogger, string, double, Exception?> Succeeded =
        LoggerMessage.Define<string, double>(
            LogLevel.Information,
            new EventId(1000, "HandlerSucceeded"),
            "{Request} succeeded in {ElapsedMilliseconds:0.0} ms");

    private static readonly Action<ILogger, string, string, double, Exception?> Failed =
        LoggerMessage.Define<string, string, double>(
            LogLevel.Warning,
            new EventId(1001, "HandlerFailed"),
            "{Request} failed with {ErrorCode} in {ElapsedMilliseconds:0.0} ms");

    public static void Completed(ILogger logger, string request, Result result, TimeSpan elapsed)
    {
        if (result.IsSuccess)
        {
            Succeeded(logger, request, elapsed.TotalMilliseconds, null);
        }
        else
        {
            Failed(logger, request, result.Error.Code, elapsed.TotalMilliseconds, null);
        }
    }

    public static void Completed(ILogger logger, string request, TimeSpan elapsed) =>
        Succeeded(logger, request, elapsed.TotalMilliseconds, null);

    public static void FailedWithException(ILogger logger, string request, Exception exception, TimeSpan elapsed) =>
        Failed(logger, request, exception.GetType().Name, elapsed.TotalMilliseconds, exception);
}
