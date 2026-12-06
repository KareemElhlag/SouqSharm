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
        app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous()
            .WithSummary("Liveness probe.")
            .WithDescription("Who: probes and anyone (anonymous). 200 'Healthy' while the process runs; no dependency is checked.");
        app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains("ready") }).AllowAnonymous()
            .WithSummary("Readiness probe.")
            .WithDescription("Who: probes and anyone (anonymous). 200 when every dependency tagged 'ready' (each module database) answers; 503 otherwise.");
        app.MapHealthChecks("/health").AllowAnonymous()
            .WithSummary("All health checks.")
            .WithDescription("Who: probes and anyone (anonymous). Runs every registered health check; 200 when all are healthy, 503 otherwise.");

        if (app.Environment.IsDevelopment())
        {
            app.MapOpenApi().AllowAnonymous()
                .WithSummary("Development: OpenAPI document.")
                .WithDescription("Who: developers, Development only. The OpenAPI 3 document of every endpoint (used by /swagger).");
            app.MapGet(SwaggerUiPage.Path, () => Results.Content(SwaggerUiPage.Html, "text/html; charset=utf-8"))
                .AllowAnonymous()
                .WithSummary("Development: Swagger UI.")
                .WithDescription("Who: developers, Development only. Swagger UI over /openapi/v1.json with a bearer-token box.")
                .ExcludeFromDescription();
        }

        app.MapControllers();
        app.MapModules();
        return app;
    }
}
