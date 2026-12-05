using System.Security.Claims;
using SouqSharm.SharedKernel.Abstractions;

namespace SouqSharm.Api.Shared.Security;

public static class ClaimsPrincipalExtensions
{
    /// <summary>The signed-in user's id (call only from [Authorize] actions: the claim is always there).</summary>
    public static Guid UserId(this ClaimsPrincipal user)
    {
        ArgumentNullException.ThrowIfNull(user);
        return Guid.Parse(user.FindFirst(SouqClaimTypes.Subject)!.Value);
    }
}
