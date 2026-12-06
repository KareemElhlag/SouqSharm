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
    [EndpointSummary("Development: throw an unhandled exception.")]
    [EndpointDescription("Who: anyone, Development environment only (404 elsewhere). Demonstrates the unified 500 error (GEN.Unexpected) without internal details; the details go to the logs.")]
    [HttpGet("errors/exception")]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public IActionResult Throw() =>
        throw new InvalidOperationException("Diagnostic exception — details must appear in logs only.");

    /// <summary>Business rule failure with parameters → 400 SK.Money.CurrencyMismatch.</summary>
    [EndpointSummary("Development: return a business rule failure.")]
    [EndpointDescription("Who: anyone, Development only. Demonstrates a 400 business error with parameters (SK.Money.CurrencyMismatch) in the unified error format.")]
    [HttpGet("errors/business")]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public IActionResult Business() =>
        FromResult(Money.Zero(Currency.EGP).Add(Money.Zero(Currency.USD)), money => Ok(money.ToString()));

    /// <summary>FluentValidation → 400 GEN.Validation with field errors; then a Result chain (Bind) for business rules.</summary>
    [EndpointSummary("Development: validate a sample price request.")]
    [EndpointDescription("Who: anyone, Development only. Demonstrates request validation (400 GEN.Validation with field errors) followed by a Result chain of business rules.")]
    [HttpPost("prices")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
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
    [EndpointSummary("Development: read the messages the development senders produced.")]
    [EndpointDescription("Who: anyone, Development only. Emails and SMS that the development senders 'sent' (OTP and reset codes included), newest first, optionally filtered by recipient. Front-end developers read codes here instead of a real inbox.")]
    [HttpGet("messages")]
    [ProducesResponseType(StatusCodes.Status200OK)]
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
    [EndpointSummary("Development: hit the strict rate limit.")]
    [EndpointDescription("Who: anyone, Development only. Uses the strict policy (login/OTP style); repeated calls answer 429 GEN.TooManyRequests.")]
    [HttpGet("limited")]
    [EnableRateLimiting(RateLimitPolicies.Strict)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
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
