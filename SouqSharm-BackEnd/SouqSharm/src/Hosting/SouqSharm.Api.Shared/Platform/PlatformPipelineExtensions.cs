using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using SouqSharm.Api.Shared.Errors;
using SouqSharm.Api.Shared.Modules;
using SouqSharm.Api.Shared.Observability;

namespace SouqSharm.Api.Shared.Platform;

/// <summary>The shared middleware order. Changing the order here changes it for every host.</summary>
public static class PlatformPipelineExtensions
{
    /// <summary>
    /// Order (outer → inner):
    /// 0 forwarded headers (real client IP/scheme from trusted proxies) → 1 response headers (trace id + security,
    /// also on errors) → 2 HSTS + HTTPS redirection (non-Development)
    /// → 3 compression → 4 error handling (exceptions + 401/403/404/429 bodies) → 5 request logging
    /// → 6 localization → 7 CORS → 8 rate limiting → endpoints.
    /// </summary>
    public static WebApplication UsePlatform(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        app.UseForwardedHeaders();
        app.UseMiddleware<ResponseHeadersMiddleware>();
        if (!app.Environment.IsDevelopment())
        {
            app.UseHsts();
            app.UseHttpsRedirection();
        }

        app.UseResponseCompression();
        app.UseErrorHandling();
        app.UseRequestLogging();
        app.UseRequestLocalization();
        app.UseCors();
        app.UseAuthentication();
        app.UseUserLogContext();
        app.UseAuthorization();
        app.UseRateLimiter();
        return app;
    }

    /// <summary>Health endpoints, OpenAPI (Development) and every registered module's endpoints.</summary>
    public static WebApplication MapPlatformEndpoints(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        // live: the process is up (no dependency checks). ready: dependencies tagged "ready" are healthy.
        // Public on purpose (probes carry no token); everything else falls under the authenticated fallback policy.
        app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
        app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains("ready") }).AllowAnonymous();
        app.MapHealthChecks("/health").AllowAnonymous();

        if (app.Environment.IsDevelopment())
        {
            app.MapOpenApi().AllowAnonymous();
            app.MapGet(SwaggerUiPage.Path, () => Results.Content(SwaggerUiPage.Html, "text/html; charset=utf-8"))
                .AllowAnonymous()
                .ExcludeFromDescription();
        }

        app.MapControllers();
        app.MapModules();
        return app;
    }
}
