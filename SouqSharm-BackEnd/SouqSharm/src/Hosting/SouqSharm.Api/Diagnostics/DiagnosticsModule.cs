using FluentValidation;
using SouqSharm.Api.Shared.Modules;

namespace SouqSharm.Api.Diagnostics;

/// <summary>
/// Development-only module that exercises every shared building block end to end (see <see cref="DiagnosticsController"/>).
/// Used by the integration tests and as a reference for how a real module is written.
/// </summary>
internal sealed class DiagnosticsModule : IModule
{
    public string Name => "Diagnostics";

    public void AddServices(IServiceCollection services, IConfiguration configuration) =>
        services.AddScoped<IValidator<DiagnosticPriceRequest>, DiagnosticPriceRequestValidator>();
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
