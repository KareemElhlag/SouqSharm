using FluentValidation;
using SouqSharm.Api.Shared.Errors;
using SouqSharm.Api.Shared.Modules;
using SouqSharm.Api.Shared.Platform;
using SouqSharm.Api.Shared.Validation;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Api.Diagnostics;

/// <summary>
/// Development-only module that exercises every shared building block end to end.
/// Used by the integration tests and as a reference for how a real module is written.
/// </summary>
internal sealed class DiagnosticsModule : IModule
{
    public string Name => "Diagnostics";

    public void AddServices(IServiceCollection services, IConfiguration configuration) =>
        services.AddScoped<IValidator<DiagnosticPriceRequest>, DiagnosticPriceRequestValidator>();

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/_diag").ExcludeFromDescription();

        // Unhandled exception → 500 GEN.Unexpected (details only in logs).
        group.MapGet("/errors/exception", IResult () =>
            throw new InvalidOperationException("Diagnostic exception — details must appear in logs only."));

        // Business rule failure with parameters → 400 SK.Money.CurrencyMismatch.
        group.MapGet("/errors/business", () =>
            Money.Zero(Currency.EGP).Add(Money.Zero(Currency.USD))
                .ToHttpResult(money => TypedResults.Ok(money.ToString())));

        // FluentValidation → 400 GEN.Validation with field errors; then a Result chain (Bind) for business rules.
        group.MapPost("/prices", (DiagnosticPriceRequest request) =>
                Currency.FromCode(request.Currency)
                    .Bind(currency => Money.Create(request.Amount, currency))
                    .ToHttpResult(money => TypedResults.Ok(new { amount = money.Amount, currency = money.Currency.Code })))
            .WithValidation<DiagnosticPriceRequest>();

        // Strict rate-limit policy (OTP/login style) → 429 GEN.TooManyRequests.
        group.MapGet("/limited", () => TypedResults.Ok())
            .RequireRateLimiting(RateLimitPolicies.Strict);
    }
}

public sealed record DiagnosticPriceRequest(decimal Amount, string? Currency);

internal sealed class DiagnosticPriceRequestValidator : AbstractValidator<DiagnosticPriceRequest>
{
    public DiagnosticPriceRequestValidator()
    {
        RuleFor(x => x.Amount).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Currency).NotEmpty().Length(3);
    }
}
