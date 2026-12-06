using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SouqSharm.Api.Shared.Platform;
using SouqSharm.Identity.Application.Registration.RegisterIndividual;
using SouqSharm.Identity.Application.Registration.RegisterMerchant;
using SouqSharm.SharedKernel.Messaging;

namespace SouqSharm.Identity.Api.Controllers;

/// <summary>
/// Account creation. Guards: registration rate limit (per client), 16 KB body, shape validation, then the handler
/// (all checks in docs/build/07-registration.md).
/// </summary>
[Route("api/identity/register")]
[AllowAnonymous]
[EnableRateLimiting(RateLimitPolicies.Registration)]
[RequestSizeLimit(16 * 1024)]
public sealed class RegistrationController : IdentityControllerBase
{
    /// <summary>Create a personal account (buyer, service requester, job seeker).</summary>
    [EndpointSummary("Register a personal (customer) account.")]
    [EndpointDescription("Who: anyone (anonymous). Creates an individual account used to buy, book and review. Email (and optional phone) must be unique (409 otherwise). The account can verify its email afterwards with the verification endpoints; checkout and booking need a verified account. Rate limited.")]
    [HttpPost("individual")]
    [ProducesResponseType<RegisterIndividualResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> RegisterIndividual(
        RegisterIndividualCommand command,
        [FromServices] ICommandHandler<RegisterIndividualCommand, RegisterIndividualResponse> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);
        var result = await handler.HandleAsync(command, cancellationToken);
        return FromResult(result, response => Created($"/api/identity/users/{response.UserId}", response));
    }

    /// <summary>
    /// Create a merchant account (email or phone, at least one). It can do nothing on the merchant side until the
    /// team links it to a store.
    /// </summary>
    [EndpointSummary("Register a merchant account.")]
    [EndpointDescription("Who: anyone (anonymous). Creates a merchant account with an email or a phone (at least one). It can do nothing on the merchant side until the team creates a store and links this account as its owner (POST /api/admin/stores/{id}/owner). Duplicate email/phone answers 409. Rate limited.")]
    [HttpPost("merchant")]
    [ProducesResponseType<RegisterMerchantResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> RegisterMerchant(
        RegisterMerchantCommand command,
        [FromServices] ICommandHandler<RegisterMerchantCommand, RegisterMerchantResponse> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);
        var result = await handler.HandleAsync(command, cancellationToken);
        return FromResult(result, response => Created($"/api/identity/users/{response.UserId}", response));
    }
}
