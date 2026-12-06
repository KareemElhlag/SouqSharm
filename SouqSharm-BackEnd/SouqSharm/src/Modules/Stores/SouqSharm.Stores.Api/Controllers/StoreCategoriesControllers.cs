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
    [EndpointSummary("List store categories (team).")]
    [EndpointDescription("Who: staff with stores.manage. Every category with its names, default capabilities and whether a direct contact is allowed.")]
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<StoreCategoryResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> List([FromServices] IQueryHandler<ListStoreCategoriesQuery, IReadOnlyList<StoreCategoryResponse>> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);
        return FromResult(await handler.HandleAsync(new ListStoreCategoriesQuery(), cancellationToken), list => Ok(list));
    }

    [EndpointSummary("Create a store category.")]
    [EndpointDescription("Who: staff with stores.manage. Slug (unique, 409 if taken), names per language, default capabilities for new stores and the direct-contact flag.")]
    [HttpPost]
    [ProducesResponseType<CreatedId>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Create(CreateStoreCategoryCommand command, [FromServices] ICommandHandler<CreateStoreCategoryCommand, Guid> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);
        return FromResult(await handler.HandleAsync(command, cancellationToken), id => Created($"/api/admin/store-categories/{id}", new CreatedId(id)));
    }

    [EndpointSummary("Update a store category.")]
    [EndpointDescription("Who: staff with stores.manage. Names, direct-contact flag and default capabilities (applies to stores created afterwards).")]
    [HttpPut("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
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
    [EndpointSummary("List store categories.")]
    [EndpointDescription("Who: anyone (anonymous). The categories used to browse stores.")]
    [HttpGet("store-categories")]
    [ProducesResponseType<IReadOnlyList<StoreCategoryResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Categories([FromServices] IQueryHandler<ListStoreCategoriesQuery, IReadOnlyList<StoreCategoryResponse>> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);
        return FromResult(await handler.HandleAsync(new ListStoreCategoriesQuery(), cancellationToken), list => Ok(list));
    }

    [EndpointSummary("Browse active stores.")]
    [EndpointDescription("Who: anyone (anonymous). Active stores only, by category and text search, paged.")]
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

    [EndpointSummary("Get a public store page.")]
    [EndpointDescription("Who: anyone (anonymous). An Active store's approved profile, approved photos (signed URLs) and public settings; other states answer 404.")]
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
