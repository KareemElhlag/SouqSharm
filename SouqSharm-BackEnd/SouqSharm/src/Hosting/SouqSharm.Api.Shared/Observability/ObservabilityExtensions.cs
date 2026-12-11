using System.Globalization;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OpenTelemetry.Exporter;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Serilog;
using Serilog.Context;
using Serilog.Events;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Observability;

namespace SouqSharm.Api.Shared.Observability;

/// <summary>
/// Logs (Serilog → console + Seq), traces and metrics (OpenTelemetry → OTLP). Every log line carries TraceId/SpanId,
/// the signed-in UserId, Application and Environment; secrets are masked by <see cref="SensitiveDataEnricher"/>.
/// Details: docs/build/11-observability-and-audit.md.
/// </summary>
public static class ObservabilityExtensions
{
    public static IHostApplicationBuilder AddObservability(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var options = new ObservabilityOptions();
        builder.Configuration.GetSection(ObservabilityOptions.SectionName).Bind(options);
        var environment = builder.Environment.EnvironmentName;

        builder.Services.AddSerilog((_, logger) =>
        {
            logger
                .MinimumLevel.Information()
                .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
                .MinimumLevel.Override("Microsoft.Hosting.Lifetime", LogEventLevel.Information)
                .ReadFrom.Configuration(builder.Configuration)
                .Enrich.FromLogContext()
                .Enrich.WithProperty("Application", options.ServiceName)
                .Enrich.WithProperty("Environment", environment)
                .Enrich.With(new SensitiveDataEnricher())
                .WriteTo.Console(formatProvider: CultureInfo.InvariantCulture);

            if (!string.IsNullOrWhiteSpace(options.Seq.Url))
            {
                logger.WriteTo.Seq(options.Seq.Url, apiKey: options.Seq.ApiKey, formatProvider: CultureInfo.InvariantCulture);
            }
        });

        builder.Services.AddHttpContextAccessor();
        builder.Services.TryAddScoped<IRequestContext, HttpRequestContext>();

        builder.Services.AddOpenTelemetry()
            .ConfigureResource(resource => resource.AddService(options.ServiceName))
            .WithTracing(tracing =>
            {
                tracing
                    .AddAspNetCoreInstrumentation(o =>
                    {
                        o.Filter = context => !context.Request.Path.StartsWithSegments("/health", StringComparison.OrdinalIgnoreCase);

                        // The SignalR hub token rides the query string (HubAccessToken); it must never
                        // reach a trace exporter through the url.query tag.
                        o.EnrichWithHttpRequest = (activity, request) =>
                        {
                            if (request.Query.ContainsKey("access_token"))
                            {
                                activity.SetTag("url.query", "access_token=REDACTED");
                            }
                        };
                    })
                    .AddHttpClientInstrumentation()
                    .AddSource("Npgsql")
                    .AddSource(SouqTelemetry.Name);
                if (!string.IsNullOrWhiteSpace(options.Otlp.TracesEndpoint))
                {
                    tracing.AddOtlpExporter(o => Configure(o, options.Otlp.TracesEndpoint, options.Otlp.Headers));
                }
            })
            .WithMetrics(metrics =>
            {
                metrics
                    .AddAspNetCoreInstrumentation()
                    .AddHttpClientInstrumentation()
                    .AddMeter(SouqTelemetry.Name);
                if (!string.IsNullOrWhiteSpace(options.Otlp.MetricsEndpoint))
                {
                    metrics.AddOtlpExporter(o => Configure(o, options.Otlp.MetricsEndpoint, options.Otlp.Headers));
                }
            });

        return builder;
    }

    /// <summary>One line per request (method, path, status, time, UserId) instead of ASP.NET Core's several.</summary>
    public static WebApplication UseRequestLogging(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);
        app.UseSerilogRequestLogging(options =>
        {
            options.GetLevel = (context, _, exception) =>
                exception is not null || context.Response.StatusCode >= 500 ? LogEventLevel.Error
                : context.Request.Path.StartsWithSegments("/health", StringComparison.OrdinalIgnoreCase) ? LogEventLevel.Verbose
                : LogEventLevel.Information;
            options.EnrichDiagnosticContext = (diagnostics, context) =>
            {
                if (context.User.FindFirst(SouqClaimTypes.Subject)?.Value is { Length: > 0 } userId)
                {
                    diagnostics.Set("UserId", userId);
                }
            };
        });
        return app;
    }

    /// <summary>After authentication: every log line written while handling the request carries the UserId.</summary>
    public static WebApplication UseUserLogContext(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);
        app.Use(async (context, next) =>
        {
            var userId = context.User.FindFirst(SouqClaimTypes.Subject)?.Value;
            if (string.IsNullOrEmpty(userId))
            {
                await next(context).ConfigureAwait(false);
                return;
            }

            using (LogContext.PushProperty("UserId", userId))
            {
                await next(context).ConfigureAwait(false);
            }
        });
        return app;
    }

    private static void Configure(OtlpExporterOptions exporter, string endpoint, string? headers)
    {
        exporter.Endpoint = new Uri(endpoint);
        exporter.Protocol = OtlpExportProtocol.HttpProtobuf;
        if (!string.IsNullOrWhiteSpace(headers))
        {
            exporter.Headers = headers;
        }
    }
}
