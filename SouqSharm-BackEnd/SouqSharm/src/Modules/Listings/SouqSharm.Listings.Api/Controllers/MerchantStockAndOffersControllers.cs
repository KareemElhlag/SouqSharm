using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using SouqSharm.Api.Shared.Security;
using SouqSharm.Listings.Application.Offers;
using SouqSharm.Listings.Application.Stock;
using SouqSharm.Listings.Domain.Products;
using SouqSharm.SharedKernel.Messaging;
using SouqSharm.SharedKernel.Paging;

namespace SouqSharm.Listings.Api.Controllers;

/// <summary>The merchant's stock: manual lines or a CSV file ("sku,quantity"). All lines apply or none; every change is logged.</summary>
[Route("api/merchant/stock")]
[Authorize(Policy = AuthPolicies.Merchant)]
public sealed class MerchantStockController : ListingsControllerBase
{
    private const long MaxFileBytes = 1024 * 1024;

    [HttpPut]
    [ProducesResponseType<StockUpdateResult>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Update(StockBody body, [FromServices] ICommandHandler<UpdateStockCommand, StockUpdateResult> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(handler);
        var lines = (body.Lines ?? [])
            .Select(l => new StockLineInput(l.ProductId, l.VariantId, l.Sku, string.Equals(l.Mode, "add", StringComparison.OrdinalIgnoreCase) ? StockChangeMode.Add : StockChangeMode.Set, l.Quantity))
            .ToList();
        var result = await handler.HandleAsync(new UpdateStockCommand(Me, null, StockSource.Manual, body.Reference, lines), cancellationToken).ConfigureAwait(false);
        return FromResult(result, value => Ok(value));
    }

    /// <summary>A CSV file (UTF-8, at most 1 MB): one "sku,quantity" per line; the quantities are counts.</summary>
    [HttpPost("import")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxFileBytes + (64 * 1024))]
    [ProducesResponseType<StockUpdateResult>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Import(IFormFile? file, [FromServices] ICommandHandler<ImportStockFileCommand, StockUpdateResult> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);
        string content = string.Empty;
        if (file is { Length: > 0 and <= MaxFileBytes })
        {
            using var reader = new StreamReader(file.OpenReadStream());
            content = await reader.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
        }

        var result = await handler.HandleAsync(new ImportStockFileCommand(Me, file?.FileName ?? string.Empty, content), cancellationToken).ConfigureAwait(false);
        return FromResult(result, value => Ok(value));
    }
}

/// <summary>The merchant's offers on their own products; each offer waits for the team.</summary>
[Route("api/merchant/offers")]
[Authorize(Policy = AuthPolicies.Merchant)]
public sealed class MerchantOffersController : ListingsControllerBase
{
    [HttpGet]
    [ProducesResponseType<PagedList<OfferListItem>>(StatusCodes.Status200OK)]
    public Task<IActionResult> List([FromQuery] int page, [FromQuery] int pageSize, [FromServices] IQueryHandler<ListMyOffersQuery, PagedList<OfferListItem>> handler, CancellationToken cancellationToken) =>
        Ask(handler, new ListMyOffersQuery(Me, PageOf(page), SizeOf(pageSize)), cancellationToken);

    /// <summary>Kind: "percent" (1–99) or "fixed" (an amount below the price); a period that does not overlap another open offer.</summary>
    [HttpPost]
    [ProducesResponseType<CreatedId>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create(OfferBody body, [FromServices] ICommandHandler<CreateOfferCommand, Guid> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(handler);
        var result = await handler.HandleAsync(new CreateOfferCommand(Me, body.ProductId, body.Kind, body.Value, body.StartsAtUtc, body.EndsAtUtc), cancellationToken).ConfigureAwait(false);
        return FromResult(result, id => Created("/api/merchant/offers", new CreatedId(id)));
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public Task<IActionResult> Change(Guid id, OfferBody body, [FromServices] ICommandHandler<ChangeOfferCommand> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        return Run(handler, new ChangeOfferCommand(Me, id, body.Kind, body.Value, body.StartsAtUtc, body.EndsAtUtc), cancellationToken);
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public Task<IActionResult> Cancel(Guid id, [FromServices] ICommandHandler<CancelOfferCommand> handler, CancellationToken cancellationToken) =>
        Run(handler, new CancelOfferCommand(Me, id), cancellationToken);
}

/// <param name="Mode">"set" (default, the counted quantity) or "add" (plus/minus).</param>
public sealed record StockLineBody(Guid? ProductId, Guid? VariantId, string? Sku, string? Mode, int Quantity);

public sealed record StockBody(string? Reference, IReadOnlyList<StockLineBody>? Lines);

public sealed record OfferBody(Guid ProductId, string Kind, decimal Value, DateTimeOffset StartsAtUtc, DateTimeOffset EndsAtUtc);
