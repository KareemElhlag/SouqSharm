using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using SouqSharm.Api.Shared.Controllers;
using SouqSharm.Api.Shared.Security;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Messaging;
using SouqSharm.SharedKernel.Paging;
using SouqSharm.Stores.Application.Categories;
using SouqSharm.Stores.Application.Stores;

namespace SouqSharm.Stores.Api.Controllers;

/// <summary>Team: store categories (name per language, direct contact allowed or not, default capabilities).</summary>
[Route("api/admin/store-categories")]
[RequirePermission(StaffPermissions.StoresManage)]
public sealed class AdminStoreCategoriesController : ApiControllerBase
{
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<StoreCategoryResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromServices] IQueryHandler<ListStoreCategoriesQuery, IReadOnlyList<StoreCategoryResponse>> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);
        return FromResult(await handler.HandleAsync(new ListStoreCategoriesQuery(), cancellationToken), list => Ok(list));
    }

    [HttpPost]
    [ProducesResponseType<CreatedId>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(CreateStoreCategoryCommand command, [FromServices] ICommandHandler<CreateStoreCategoryCommand, Guid> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);
        return FromResult(await handler.HandleAsync(command, cancellationToken), id => Created($"/api/admin/store-categories/{id}", new CreatedId(id)));
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(Guid id, StoreCategoryBody body, [FromServices] ICommandHandler<UpdateStoreCategoryCommand> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(handler);
        return FromResult(await handler.HandleAsync(new UpdateStoreCategoryCommand(id, body.Names, body.AllowsDirectContact, body.DefaultCapabilities), cancellationToken));
    }
}

/// <summary>Public: browse active stores and their categories (no sign-in).</summary>
[Route("api")]
[AllowAnonymous]
public sealed class PublicStoresController : ApiControllerBase
{
    [HttpGet("store-categories")]
    [ProducesResponseType<IReadOnlyList<StoreCategoryResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Categories([FromServices] IQueryHandler<ListStoreCategoriesQuery, IReadOnlyList<StoreCategoryResponse>> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);
        return FromResult(await handler.HandleAsync(new ListStoreCategoriesQuery(), cancellationToken), list => Ok(list));
    }

    [HttpGet("stores")]
    [ProducesResponseType<PagedList<PublicStoreListItem>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] Guid? categoryId,
        [FromQuery] string? search,
        [FromQuery] int page,
        [FromQuery] int pageSize,
        [FromServices] IQueryHandler<ListPublicStoresQuery, PagedList<PublicStoreListItem>> handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);
        var query = new ListPublicStoresQuery(categoryId, search, Math.Max(page, 1), pageSize <= 0 ? PageRequest.DefaultPageSize : pageSize);
        return FromResult(await handler.HandleAsync(query, cancellationToken), list => Ok(list));
    }

    [HttpGet("stores/{id:guid}")]
    [ProducesResponseType<PublicStoreResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(Guid id, [FromServices] IQueryHandler<GetPublicStoreQuery, PublicStoreResponse> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);
        return FromResult(await handler.HandleAsync(new GetPublicStoreQuery(id), cancellationToken), store => Ok(store));
    }
}

public sealed record StoreCategoryBody(IReadOnlyDictionary<string, string> Names, bool AllowsDirectContact, int DefaultCapabilities);
