using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using SouqSharm.Api.Shared.Security;
using SouqSharm.Identity.Api.Security;
using SouqSharm.Identity.Application.Staff;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Messaging;

namespace SouqSharm.Identity.Api.Controllers;

/// <summary>Internal team accounts (team dashboard).</summary>
[Route("api/admin/staff")]
[RequirePermission(StaffPermissions.StaffManage)]
public sealed class StaffAdminController : IdentityControllerBase
{
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<StaffResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> List(
        [FromServices] IQueryHandler<ListStaffQuery, IReadOnlyList<StaffResponse>> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);
        var result = await handler.HandleAsync(new ListStaffQuery(), cancellationToken);
        return FromResult(result, value => Ok(value));
    }

    [HttpPost]
    [ProducesResponseType<CreateStaffResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(
        CreateStaffCommand command,
        [FromServices] ICommandHandler<CreateStaffCommand, CreateStaffResponse> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);
        var result = await handler.HandleAsync(command, cancellationToken);
        return FromResult(result, response => Created($"/api/admin/staff/{response.UserId}", response));
    }

    [HttpPut("{id:guid}/permissions")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SetPermissions(
        Guid id,
        SetStaffPermissionsBody body,
        [FromServices] ICommandHandler<SetStaffPermissionsCommand> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(handler);
        return FromResult(await handler.HandleAsync(new SetStaffPermissionsCommand(id, body.Permissions), cancellationToken));
    }
}

/// <summary>The signed-in staff member (team dashboard header and menu).</summary>
[Route("api/admin/me")]
[Authorize(Policy = AuthPolicies.Staff)]
public sealed class StaffMeController : IdentityControllerBase
{
    [HttpGet]
    [ProducesResponseType<StaffResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Get(
        [FromServices] IQueryHandler<GetStaffMeQuery, StaffResponse> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);
        var result = await handler.HandleAsync(new GetStaffMeQuery(CurrentUserId), cancellationToken);
        return FromResult(result, value => Ok(value));
    }
}

public sealed record SetStaffPermissionsBody(IReadOnlyList<string> Permissions);
