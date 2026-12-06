using System.Globalization;
using System.Net;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using SouqSharm.Api.Shared.Errors;
using SouqSharm.Api.Shared.Observability;
using SouqSharm.Api.Shared.Security;
using SouqSharm.Api.Shared.Validation;
using SouqSharm.SharedKernel.Abstractions;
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
                options => options.RateLimiting is { PermitLimit: > 0, WindowSeconds: > 0, StrictPermitLimit: > 0, StrictWindowSeconds: > 0, RegistrationPermitLimit: > 0, RegistrationWindowSeconds: > 0 },
                "Platform:RateLimiting limits and windows must be greater than zero.")
            .Validate(
                options => options.ForwardedHeaders.ForwardLimit > 0
                    && options.ForwardedHeaders.KnownProxies.All(proxy => IPAddress.TryParse(proxy, out _))
                    && options.ForwardedHeaders.KnownNetworks.All(network => System.Net.IPNetwork.TryParse(network, out _)),
                "Platform:ForwardedHeaders: ForwardLimit must be > 0, KnownProxies must be IP addresses and KnownNetworks CIDR ranges (e.g. 10.0.0.0/8).")
            .ValidateOnStart();

        services.TryAddSingleton(TimeProvider.System);

        // Controllers (MVC): FluentValidation runs on every action argument; unreadable bodies use the same error shape.
        services.AddControllers(options => options.Filters.Add<FluentValidationActionFilter>())
            .ConfigureApiBehaviorOptions(options =>
            {
                options.InvalidModelStateResponseFactory = ModelStateErrors.ToResponse;
                options.SuppressMapClientErrors = true;
            });
        services.Configure<MvcOptions>(options =>
            options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true);

        // Authentication schemes are added by the Identity module; authorization policies by any module.
        // Fail closed: an endpoint without [Authorize] or [AllowAnonymous] requires a signed-in user.
        services.AddAuthentication();
        services.AddAuthorization(options =>
            options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

        // Client IP and scheme from trusted proxies only (Platform:ForwardedHeaders).
        services.AddOptions<ForwardedHeadersOptions>()
            .Configure<IOptions<PlatformOptions>>((forwarded, platform) =>
            {
                var settings = platform.Value.ForwardedHeaders;
                forwarded.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
                forwarded.ForwardLimit = settings.ForwardLimit;
                foreach (var proxy in settings.KnownProxies)
                {
                    forwarded.KnownProxies.Add(IPAddress.Parse(proxy));
                }

                foreach (var network in settings.KnownNetworks)
                {
                    forwarded.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(network));
                }
            });

        // Who is calling (from the access token claims). Anonymous requests get an empty user.
        services.AddHttpContextAccessor();
        services.TryAddScoped<ClaimsCurrentUser>();
        services.TryAddScoped<ICurrentUser>(sp => sp.GetRequiredService<ClaimsCurrentUser>());
        services.AddErrorHandling();
        services.AddHealthChecks();
        services.AddOpenApi();

        // Logs (Serilog → console + Seq, secrets masked), traces and metrics (OpenTelemetry). One line per request,
        // no headers or bodies (privacy).
        builder.AddObservability();

        // Languages come from the setting Platform:Languages (default ar, en, ru): adding one needs no code change.
        var languages = SupportedLanguages.From(builder.Configuration.GetSection("Platform:Languages").Get<string[]>()
            ?? builder.Configuration["Platform:Languages"]?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        services.Replace(ServiceDescriptor.Singleton<ISupportedLanguages>(languages));

        // Local time zone for "today" and local dates (setting Platform:TimeZone, default Africa/Cairo). Storage stays UTC.
        services.Replace(ServiceDescriptor.Singleton<IPlatformTimeZone>(PlatformTimeZone.From(builder.Configuration["Platform:TimeZone"])));
        services.Configure<RequestLocalizationOptions>(options =>
        {
            var cultures = languages.All.Select(l => l.ToIsoCode()).Where(IsKnownCulture).ToArray();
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
                    .AllowCredentials()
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

            options.AddPolicy(RateLimitPolicies.Registration, context =>
            {
                var settings = context.RequestServices.GetRequiredService<IOptions<PlatformOptions>>().Value.RateLimiting;
                return RateLimitPartition.GetFixedWindowLimiter(ClientKey(context), _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = settings.RegistrationPermitLimit,
                    Window = TimeSpan.FromSeconds(settings.RegistrationWindowSeconds),
                    QueueLimit = 0,
                });
            });

            options.AddPolicy(RateLimitPolicies.Uploads, context =>
            {
                var settings = context.RequestServices.GetRequiredService<IOptions<PlatformOptions>>().Value.RateLimiting;
                return RateLimitPartition.GetFixedWindowLimiter(ClientKey(context), _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = settings.UploadPermitLimit,
                    Window = TimeSpan.FromSeconds(settings.UploadWindowSeconds),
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

    /// <summary>
    /// Partition key per client: the signed-in user (one person on a shared network does not use up everyone's budget),
    /// otherwise the IP (already corrected by the forwarded headers of trusted proxies).
    /// </summary>
    private static string ClientKey(HttpContext context) =>
        context.User.FindFirst(SouqClaimTypes.Subject)?.Value is { Length: > 0 } subject
            ? "user:" + subject
            : "ip:" + (context.Connection.RemoteIpAddress?.ToString() ?? "unknown");

    private static bool IsKnownCulture(string name)
    {
        try
        {
            return !System.Globalization.CultureInfo.GetCultureInfo(name, predefinedOnly: true).Equals(System.Globalization.CultureInfo.InvariantCulture);
        }
        catch (System.Globalization.CultureNotFoundException)
        {
            return false;
        }
    }
}
