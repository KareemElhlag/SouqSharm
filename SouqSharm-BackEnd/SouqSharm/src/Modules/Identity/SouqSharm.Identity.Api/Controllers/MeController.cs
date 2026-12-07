using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using SouqSharm.Api.Shared.Security;
using SouqSharm.Identity.Application.Me;
using SouqSharm.SharedKernel.Messaging;

namespace SouqSharm.Identity.Api.Controllers;

[Route("api/identity/me")]
[Authorize]
public sealed class MeController : IdentityControllerBase
{
    /// <summary>The signed-in account.</summary>
    [EndpointSummary("Get the signed-in account.")]
    [EndpointDescription("Who: any signed-in account (customer, merchant or staff). Returns the account summary (with the preferred language), email and phone with their confirmation flags, the account status and, for customers, the profile (first name, last name, city).")]
    [HttpGet]
    [ProducesResponseType<MeResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Get(
        [FromServices] IQueryHandler<GetMeQuery, MeResponse> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);
        var result = await handler.HandleAsync(new GetMeQuery(CurrentUserId), cancellationToken);
        return FromResult(result, value => Ok(value));
    }

    [EndpointSummary("Update my customer profile.")]
    [EndpointDescription("Who: individual customers (merchants and staff get 403). Replaces the editable profile in one call: firstName and lastName (required, 1-100 characters), preferredLanguage (required, one of the platform's enabled languages) and city (optional, up to 100 characters; empty clears it). Email, phone and date of birth are not changed here. The account row is audited with old and new values and an identity.profile.updated event lists the edited fields. Returns the same body as GET /api/identity/me; the language inside the access token changes on the next refresh. Body example: {\"firstName\":\"Mona\",\"lastName\":\"Hassan\",\"preferredLanguage\":\"ar\",\"city\":\"Sharm El Sheikh\"}.")]
    [HttpPut("profile")]
    [Authorize(Policy = AuthPolicies.Individual)]
    [ProducesResponseType<MeResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateProfile(
        MyProfileBody body,
        [FromServices] ICommandHandler<UpdateMyProfileCommand, MeResponse> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(handler);
        var result = await handler.HandleAsync(
            new UpdateMyProfileCommand(CurrentUserId, body.FirstName, body.LastName, body.PreferredLanguage, body.City), cancellationToken);
        return FromResult(result, value => Ok(value));
    }
}

public sealed record MyProfileBody(string? FirstName, string? LastName, string? PreferredLanguage, string? City);
