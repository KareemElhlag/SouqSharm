using Microsoft.AspNetCore.Diagnostics;
using SouqSharm.Api.Shared.Platform;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Errors;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Api.Shared.Errors;

/// <summary>
/// Catches every unhandled exception. The client only gets the unified response
/// (GEN.Unexpected + traceId); the exception details go to the logs with the same traceId.
/// </summary>
internal sealed partial class GlobalExceptionHandler(
    ErrorResponseFactory responses,
    ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (exception is OperationCanceledException && httpContext.RequestAborted.IsCancellationRequested)
        {
            LogRequestAborted(logger, httpContext.Request.Method, httpContext.Request.Path);
            return true;
        }

        Error error;
        if (exception is BadHttpRequestException { StatusCode: StatusCodes.Status400BadRequest })
        {
            // Malformed body / missing required parameter.
            LogBadRequest(logger, exception, httpContext.Request.Method, httpContext.Request.Path);
            error = new Error(SharedKernelErrorCodes.General.Validation);
        }
        else if (exception is ConcurrencyConflictException)
        {
            // Optimistic concurrency: another request saved the same row first. The client reloads and retries.
            LogConflict(logger, httpContext.Request.Method, httpContext.Request.Path);
            error = new Error(SharedKernelErrorCodes.General.Conflict);
        }
        else if (exception is UniqueConstraintException unique)
        {
            // A unique rule in the database: the module's own error when it mapped the constraint, else GEN.Duplicate.
            LogDuplicate(logger, httpContext.Request.Method, httpContext.Request.Path, unique.ConstraintName);
            error = httpContext.RequestServices.GetService<IUniqueConstraintErrors>()?.Find(unique.ConstraintName)
                ?? new Error(SharedKernelErrorCodes.General.Duplicate);
        }
        else if (exception is LockTimeoutException)
        {
            // A row/advisory lock was held by another request longer than the lock timeout: retry shortly.
            LogBusy(logger, httpContext.Request.Method, httpContext.Request.Path);
            error = new Error(SharedKernelErrorCodes.General.Busy);
        }
        else
        {
            LogUnhandled(logger, exception, httpContext.Request.Method, httpContext.Request.Path, RequestTrace.GetTraceId(httpContext));
            error = new Error(SharedKernelErrorCodes.General.Unexpected);
        }

        await responses.WriteAsync(httpContext, error);
        return true;
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Unhandled exception on {Method} {Path} (traceId {TraceId}).")]
    private static partial void LogUnhandled(ILogger logger, Exception exception, string method, string path, string traceId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Concurrency conflict on {Method} {Path}.")]
    private static partial void LogConflict(ILogger logger, string method, string path);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Unique constraint {Constraint} violated on {Method} {Path}.")]
    private static partial void LogDuplicate(ILogger logger, string method, string path, string constraint);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Lock timeout (busy) on {Method} {Path}.")]
    private static partial void LogBusy(ILogger logger, string method, string path);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Bad request on {Method} {Path}.")]
    private static partial void LogBadRequest(ILogger logger, Exception exception, string method, string path);

    [LoggerMessage(Level = LogLevel.Information, Message = "Request aborted by the client on {Method} {Path}.")]
    private static partial void LogRequestAborted(ILogger logger, string method, string path);
}
