namespace SouqSharm.Api.Shared.Platform;

/// <summary>
/// Adds the trace id and API security headers to every response, including error responses.
/// </summary>
internal sealed class ResponseHeadersMiddleware(RequestDelegate next)
{
    public Task InvokeAsync(HttpContext context)
    {
        context.Response.OnStarting(
            static state =>
            {
                var httpContext = (HttpContext)state;
                var headers = httpContext.Response.Headers;

                headers[RequestTrace.HeaderName] = RequestTrace.GetTraceId(httpContext);
                headers["X-Content-Type-Options"] = "nosniff";
                headers["X-Frame-Options"] = "DENY";
                headers["Referrer-Policy"] = "no-referrer";
                headers["Content-Security-Policy"] = httpContext.Request.Path.Equals(SwaggerUiPage.Path, StringComparison.OrdinalIgnoreCase)
                    ? SwaggerUiPage.ContentSecurityPolicy
                    : "default-src 'none'; frame-ancestors 'none'";
                headers["Cross-Origin-Resource-Policy"] = "same-site";
                return Task.CompletedTask;
            },
            context);

        return next(context);
    }
}
