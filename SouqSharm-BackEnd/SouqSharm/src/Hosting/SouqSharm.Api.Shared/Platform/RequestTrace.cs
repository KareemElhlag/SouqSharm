using System.Diagnostics;

namespace SouqSharm.Api.Shared.Platform;

/// <summary>
/// The single source of the request trace id (W3C traceparent when tracing is active).
/// The same value goes to the X-Trace-Id header, the error body and the logs.
/// </summary>
public static class RequestTrace
{
    public const string HeaderName = "X-Trace-Id";

    public static string GetTraceId(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return Activity.Current?.Id ?? context.TraceIdentifier;
    }
}
