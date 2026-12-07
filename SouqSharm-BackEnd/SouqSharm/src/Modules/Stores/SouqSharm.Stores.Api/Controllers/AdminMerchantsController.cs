using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using SouqSharm.Api.Shared.Controllers;
using SouqSharm.Api.Shared.Security;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Messaging;
using SouqSharm.SharedKernel.Paging;
using SouqSharm.Stores.Application.Stores;

namespace SouqSharm.Stores.Api.Controllers;

/// <summary>Team dashboard: merchant accounts to link as store owners.</summary>
[Route("api/admin/merchants")]
[RequirePermission(StaffPermissions.StoresManage)]
public sealed class AdminMerchantsController : ApiControllerBase
{
    [EndpointSummary("Search merchant accounts, e.g. those not linked to a store yet.")]
    [EndpointDescription("Who: staff with stores.manage. Live merchant accounts, newest first, paged (pageSize up to 100), with a search over the email, the phone and the name. unlinked=true keeps only merchants without a store (the ones to pass to POST /api/admin/stores/{id}/owner); otherwise each merchant shows its store id, number and status when linked. canBeLinked is true when the merchant has no store, is Active and has its email confirmed (when it has one), the same account checks the link makes. Example: GET /api/admin/merchants?unlinked=true&search=ahmed.")]
    [HttpGet]
    [ProducesResponseType<PagedList<MerchantListItem>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> List(
        [FromQuery] bool unlinked,
        [FromQuery] string? search,
        [FromQuery] int page,
        [FromQuery] int pageSize,
        [FromServices] IQueryHandler<ListMerchantsQuery, PagedList<MerchantListItem>> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);
        var query = new ListMerchantsQuery(unlinked, search, Math.Max(page, 1), pageSize <= 0 ? PageRequest.DefaultPageSize : pageSize);
        return FromResult(await handler.HandleAsync(query, cancellationToken), list => Ok(list));
    }
}
