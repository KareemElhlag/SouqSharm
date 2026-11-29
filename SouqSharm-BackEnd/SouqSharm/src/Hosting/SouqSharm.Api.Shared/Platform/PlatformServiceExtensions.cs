using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.AspNetCore.HttpLogging;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using SouqSharm.Api.Shared.Errors;
using SouqSharm.SharedKernel.Errors;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Api.Shared.Platform;

/// <summary>
/// One call that registers every cross-cutting service an HTTP host needs.
/// Pair with <see cref="PlatformPipelineExtensions.UsePlatform"/> and <see cref="PlatformPipelineExtensions.MapPlatformEndpoints"/>.
/// </summary>
public static class PlatformServiceExtensions
{
    public static IHostApplicationBuilder AddPlatform(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var services = builder.Services;

        services.AddOptions<PlatformOptions>()
            .Bind(builder.Configuration.GetSection(PlatformOptions.SectionName))
            .Validate(
                options => options.RateLimiting is { PermitLimit: > 0, WindowSeconds: > 0, StrictPermitLimit: > 0, StrictWindowSeconds: > 0 },
                "Platform:RateLimiting limits and windows must be greater than zero.")
            .ValidateOnStart();

        services.TryAddSingleton(TimeProvider.System);
        services.AddErrorHandling();
        services.AddHealthChecks();
        services.AddOpenApi();

        // Request logging: method, path, status, duration in one line. No headers/bodies (privacy).
        services.AddHttpLogging(options =>
        {
            options.LoggingFields = HttpLoggingFields.RequestMethod
                | HttpLoggingFields.RequestPath
                | HttpLoggingFields.ResponseStatusCode
                | HttpLoggingFields.Duration;
            options.CombineLogs = true;
        });

        // Languages come from LanguageCode, so adding a language there is enough.
        services.Configure<RequestLocalizationOptions>(options =>
        {
            var cultures = Enum.GetValues<LanguageCode>().Select(l => l.ToIsoCode()).ToArray();
            options.SetDefaultCulture(LanguageCode.English.ToIsoCode())
                .AddSupportedCultures(cultures)
                .AddSupportedUICultures(cultures);
            options.ApplyCurrentCultureToResponseHeaders = true;
        });

        services.AddResponseCompression();
        services.AddOptions<ResponseCompressionOptions>()
            .Configure<IOptions<PlatformOptions>>((compression, platform) =>
            {
                compression.EnableForHttps = platform.Value.Compression.EnableForHttps;
                compression.Providers.Add<BrotliCompressionProvider>();
                compression.Providers.Add<GzipCompressionProvider>();
            });

        services.AddCors();
        services.AddOptions<CorsOptions>()
            .Configure<IOptions<PlatformOptions>>((cors, platform) =>
                cors.AddDefaultPolicy(policy => policy
                    .WithOrigins(platform.Value.Cors.AllowedOrigins)
                    .AllowAnyHeader()
                    .AllowAnyMethod()
                    .WithExposedHeaders(RequestTrace.HeaderName)));

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
            {
                var settings = context.RequestServices.GetRequiredService<IOptions<PlatformOptions>>().Value.RateLimiting;
                return RateLimitPartition.GetFixedWindowLimiter(ClientKey(context), _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = settings.PermitLimit,
                    Window = TimeSpan.FromSeconds(settings.WindowSeconds),
                    QueueLimit = 0,
                });
            });

            options.AddPolicy(RateLimitPolicies.Strict, context =>
            {
                var settings = context.RequestServices.GetRequiredService<IOptions<PlatformOptions>>().Value.RateLimiting;
                return RateLimitPartition.GetFixedWindowLimiter(ClientKey(context), _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = settings.StrictPermitLimit,
                    Window = TimeSpan.FromSeconds(settings.StrictWindowSeconds),
                    QueueLimit = 0,
                });
            });

            options.OnRejected = async (context, cancellationToken) =>
            {
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                {
                    context.HttpContext.Response.Headers.RetryAfter =
                        ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
                }

                var responses = context.HttpContext.RequestServices.GetRequiredService<ErrorResponseFactory>();
                await responses.WriteAsync(context.HttpContext, new Error(SharedKernelErrorCodes.General.TooManyRequests));
            };
        });

        return builder;
    }

    /// <summary>Partition key per client. Uses the IP until authentication exists; then the user id should win.</summary>
    private static string ClientKey(HttpContext context) =>
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
}
