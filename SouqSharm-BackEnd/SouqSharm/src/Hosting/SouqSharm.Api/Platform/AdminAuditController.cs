using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using SouqSharm.Api.Shared.Controllers;
using SouqSharm.Api.Shared.Security;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Infrastructure.Auditing;
using SouqSharm.SharedKernel.Paging;

namespace SouqSharm.Api.Platform;

/// <summary>Team: read the audit trail (separate permission audit.read; nothing here changes data).</summary>
[Route("api/admin/audit")]
[RequirePermission(StaffPermissions.AuditRead)]
public sealed class AdminAuditController : ApiControllerBase
{
    [EndpointSummary("Read the audit trail.")]
    [EndpointDescription("Who: staff with audit.read (no manage permission includes it). Newest first, paged (pageSize max 100), filtered by action (an action or its prefix, e.g. identity.staff), entityType, entityId, actorUserId and a time range from (inclusive) to (exclusive), ISO 8601. Each row: id, time, actor id and type, action, entity type and id, and details with secrets masked and contacts partly hidden. IP address, user agent and trace id are not returned.")]
    [HttpGet]
    [ProducesResponseType<PagedList<AuditEntryView>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> List(
        [FromQuery] string? action,
        [FromQuery] string? entityType,
        [FromQuery] string? entityId,
        [FromQuery] Guid? actorUserId,
        [FromQuery] DateTimeOffset? from,
        [FromQuery] DateTimeOffset? to,
        [FromQuery] int page,
        [FromQuery] int pageSize,
        [FromServices] AuditReader reader,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(reader);
        var filter = new AuditFilter(action, entityType, entityId, actorUserId, from, to);
        var request = new PageRequest(Math.Max(page, 1), pageSize <= 0 ? PageRequest.DefaultPageSize : pageSize);
        return Ok(await reader.ListAsync(filter, request, cancellationToken));
    }
}
