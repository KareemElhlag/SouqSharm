using Microsoft.AspNetCore.Authorization;
using SouqSharm.Identity.Application.Abstractions;
using SouqSharm.SharedKernel.Abstractions;

namespace SouqSharm.Identity.Api.Security;

/// <summary>One staff permission, checked live (see <see cref="IStaffPermissionReader"/>).</summary>
public sealed class StaffPermissionRequirement(string permission) : IAuthorizationRequirement
{
    public string Permission { get; } = permission;
}

internal sealed class StaffPermissionHandler(IStaffPermissionReader permissions) : AuthorizationHandler<StaffPermissionRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, StaffPermissionRequirement requirement)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(requirement);

        if (!context.User.HasClaim(SouqClaimTypes.AccountType, SouqClaimTypes.AccountTypeStaff)
            || !Guid.TryParse(context.User.FindFirst(SouqClaimTypes.Subject)?.Value, out var userId))
        {
            return;
        }

        var held = await permissions.GetAsync(userId).ConfigureAwait(false);
        if (held.Contains(requirement.Permission))
        {
            context.Succeed(requirement);
        }
    }
}
