using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using SouqSharm.Identity.Application.Me;
using SouqSharm.SharedKernel.Messaging;

namespace SouqSharm.Identity.Api.Controllers;

[Route("api/identity/me")]
[Authorize]
public sealed class MeController : IdentityControllerBase
{
    /// <summary>The signed-in account.</summary>
    [EndpointSummary("Get the signed-in account.")]
    [EndpointDescription("Who: any signed-in account (customer, merchant or staff). Returns the account summary, email and phone with their confirmation flags, and the account status.")]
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
}
