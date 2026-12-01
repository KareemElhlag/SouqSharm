using SouqSharm.Api.Shared.Platform;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Errors;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Api.Shared.Errors;

/// <summary>
/// The only place that turns an <see cref="Error"/> into the HTTP error response.
/// Status, type and message come from the catalog; nothing is hard-coded per error.
/// </summary>
public sealed partial class ErrorResponseFactory(
    IErrorCatalog catalog,
    IClock clock,
    ILogger<ErrorResponseFactory> logger)
{
    private const string ContentType = "application/problem+json";

    public ErrorResponse Create(Error error, HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(error);
        ArgumentNullException.ThrowIfNull(context);

        var language = ErrorLanguageResolver.Resolve(context);
        var definition = Find(error.Code);

        IReadOnlyList<FieldErrorResponse>? fields = null;
        if (error is ValidationError validation)
        {
            fields = validation.Errors
                .Select(inner =>
                {
                    var innerDefinition = Find(inner.Code);
                    return new FieldErrorResponse(
                        inner.Field,
                        innerDefinition.Code,
                        innerDefinition.FormatMessage(language, inner.Parameters));
                })
                .ToArray();
        }

        return new ErrorResponse(
            definition.HttpStatus,
            definition.Code,
            definition.Type.ToString(),
            definition.FormatMessage(language, error.Parameters),
            RequestTrace.GetTraceId(context),
            clock.UtcNow,
            fields);
    }

    public Task WriteAsync(HttpContext context, Error error)
    {
        ArgumentNullException.ThrowIfNull(context);

        var response = Create(error, context);
        context.Response.StatusCode = response.Status;
        if (error.Code == SharedKernelErrorCodes.General.Busy)
        {
            // A lock is held for at most a couple of seconds: tell clients when to retry.
            context.Response.Headers.RetryAfter = "1";
        }

        return context.Response.WriteAsJsonAsync(response, options: null, contentType: ContentType, context.RequestAborted);
    }

    private ErrorDefinition Find(string code)
    {
        if (catalog.TryGet(code, out var definition))
        {
            return definition;
        }

        LogUnknownCode(logger, code);

        return catalog.TryGet(SharedKernelErrorCodes.General.Unexpected, out var unexpected)
            ? unexpected
            : throw new InvalidOperationException($"The catalog has no '{SharedKernelErrorCodes.General.Unexpected}' entry.");
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Error code '{Code}' is not in the error catalog; returning GEN.Unexpected.")]
    private static partial void LogUnknownCode(ILogger logger, string code);
}
