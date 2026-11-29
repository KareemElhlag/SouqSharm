using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using SouqSharm.Api.Shared.Errors;
using SouqSharm.Api.Shared.Modules;

namespace SouqSharm.Api.Shared.Platform;

/// <summary>The shared middleware order. Changing the order here changes it for every host.</summary>
public static class PlatformPipelineExtensions
{
    /// <summary>
    /// Order (outer → inner):
    /// 1 response headers (trace id + security, also on errors) → 2 HSTS (non-Development)
    /// → 3 compression → 4 error handling (exceptions + 401/403/404/429 bodies) → 5 request logging
    /// → 6 localization → 7 CORS → 8 rate limiting → endpoints.
    /// </summary>
    public static WebApplication UsePlatform(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        app.UseMiddleware<ResponseHeadersMiddleware>();
        if (!app.Environment.IsDevelopment())
        {
            app.UseHsts();
        }

        app.UseResponseCompression();
        app.UseErrorHandling();
        app.UseHttpLogging();
        app.UseRequestLocalization();
        app.UseCors();
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseRateLimiter();
        return app;
    }

    /// <summary>Health endpoints, OpenAPI (Development) and every registered module's endpoints.</summary>
    public static WebApplication MapPlatformEndpoints(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        // live: the process is up (no dependency checks). ready: dependencies tagged "ready" are healthy.
        app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
        app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains("ready") });
        app.MapHealthChecks("/health");

        if (app.Environment.IsDevelopment())
        {
            app.MapOpenApi();
        }

        app.MapControllers();
        app.MapModules();
        return app;
    }
}
