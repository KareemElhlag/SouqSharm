using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.RateLimiting;
using SouqSharm.Api.Shared.Controllers;
using SouqSharm.Api.Shared.Platform;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;
using SouqSharm.SharedServices.Notifications.Development;

namespace SouqSharm.Api.Diagnostics;

/// <summary>Development-only checks of the shared platform (404 in every other environment).</summary>
[Route("_diag")]
[AllowAnonymous]
[DevelopmentOnly]
[ApiExplorerSettings(IgnoreApi = true)]
public sealed class DiagnosticsController : ApiControllerBase
{
    /// <summary>Unhandled exception → 500 GEN.Unexpected (details only in logs).</summary>
    [HttpGet("errors/exception")]
    public IActionResult Throw() =>
        throw new InvalidOperationException("Diagnostic exception — details must appear in logs only.");

    /// <summary>Business rule failure with parameters → 400 SK.Money.CurrencyMismatch.</summary>
    [HttpGet("errors/business")]
    public IActionResult Business() =>
        FromResult(Money.Zero(Currency.EGP).Add(Money.Zero(Currency.USD)), money => Ok(money.ToString()));

    /// <summary>FluentValidation → 400 GEN.Validation with field errors; then a Result chain (Bind) for business rules.</summary>
    [HttpPost("prices")]
    public IActionResult Prices(DiagnosticPriceRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return FromResult(
            Currency.FromCode(request.Currency).Bind(currency => Money.Create(request.Amount, currency)),
            money => Ok(new { amount = money.Amount, currency = money.Currency.Code }));
    }

    /// <summary>
    /// Messages the development email/SMS senders "sent" (codes included), newest first: frontend developers read OTPs
    /// here instead of a real inbox. ?to=email-or-+20… filters by recipient.
    /// </summary>
    [HttpGet("messages")]
    public IActionResult Messages([FromQuery] string? to, [FromServices] IServiceProvider services)
    {
        ArgumentNullException.ThrowIfNull(services);
        var log = services.GetService<DevelopmentMessageLog>();
        if (log is null)
        {
            return NotFound();
        }

        return Ok(string.IsNullOrWhiteSpace(to) ? log.All : log.For(to));
    }

    /// <summary>Strict rate-limit policy (OTP/login style) → 429 GEN.TooManyRequests.</summary>
    [HttpGet("limited")]
    [EnableRateLimiting(RateLimitPolicies.Strict)]
    public IActionResult Limited() => Ok();
}

/// <summary>Hides the action outside Development (plain 404, as if it did not exist).</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
internal sealed class DevelopmentOnlyAttribute : Attribute, IResourceFilter
{
    public void OnResourceExecuting(ResourceExecutingContext context)
    {
        if (!context.HttpContext.RequestServices.GetRequiredService<IHostEnvironment>().IsDevelopment())
        {
            context.Result = new NotFoundResult();
        }
    }

    public void OnResourceExecuted(ResourceExecutedContext context)
    {
    }
}
