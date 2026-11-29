using Microsoft.AspNetCore.Mvc;
using SouqSharm.Api.Shared.Controllers;
using SouqSharm.Identity.Domain.Sessions;
using SouqSharm.SharedKernel.Abstractions;

namespace SouqSharm.Identity.Api.Controllers;

/// <summary>Shared helpers for Identity controllers: who is calling, from which device.</summary>
public abstract class IdentityControllerBase : ApiControllerBase
{
    /// <summary>The signed-in user (only call from [Authorize] actions).</summary>
    protected Guid CurrentUserId => Guid.Parse(User.FindFirst(SouqClaimTypes.Subject)!.Value);

    protected Guid CurrentSessionId => Guid.Parse(User.FindFirst(SouqClaimTypes.SessionId)!.Value);

    /// <summary>From the connection, not the body. Behind a proxy, ForwardedHeaders must be configured to get the real IP.</summary>
    protected ClientDevice CurrentDevice => new(
        HttpContext.Connection.RemoteIpAddress?.ToString(),
        Request.Headers.UserAgent.ToString());
}
