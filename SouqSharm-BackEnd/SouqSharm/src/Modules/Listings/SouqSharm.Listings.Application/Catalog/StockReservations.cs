using SouqSharm.Listings.Application.Abstractions;
using SouqSharm.Listings.Application.Common;
using SouqSharm.Listings.Contracts;
using SouqSharm.Listings.Domain.Errors;
using SouqSharm.Listings.Domain.Products;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Listings.Application.Catalog;

/// <summary>
/// <see cref="IStockReservations"/>: stock taken at Requested and given back at Cancelled (Q2), all lines or none,
/// under row locks (the last piece goes to one buyer), logged with the order number.
/// </summary>
public sealed class StockReservations(IProductRepository products, IListingsUnitOfWork unitOfWork, IClock clock) : IStockReservations
{
    public Task<Result> ReserveAsync(IReadOnlyList<StockReservationLine> lines, string reference, CancellationToken cancellationToken = default) =>
        ApplyAsync(lines, reference, StockSource.Order, -1, cancellationToken);

    public Task<Result> ReleaseAsync(IReadOnlyList<StockReservationLine> lines, string reference, CancellationToken cancellationToken = default) =>
        ApplyAsync(lines, reference, StockSource.OrderCancelled, 1, cancellationToken);

    private Task<Result> ApplyAsync(IReadOnlyList<StockReservationLine> lines, string reference, StockSource source, int sign, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(lines);
        if (lines.Count == 0 || lines.Any(l => l.Quantity <= 0))
        {
            return Task.FromResult<Result>(ListingErrors.StockQuantityInvalid);
        }

        return unitOfWork.ExecuteInTransactionAsync(
            async ct =>
            {
                var ids = lines.Select(l => new ProductId(l.ProductId)).Distinct().ToList();
                var loaded = (await products.ListByIdsAsync(ids, ct).ConfigureAwait(false)).ToDictionary(p => p.Id);
                if (loaded.Count != ids.Count)
                {
                    return Result.Failure(ListingErrors.ProductNotFound);
                }

                var now = clock.UtcNow;
                foreach (var product in loaded.Values.OrderBy(p => p.Id.Value))
                {
                    await ProductLocks.LockAsync(unitOfWork, product, ct).ConfigureAwait(false);
                    var changes = lines.Where(l => l.ProductId == product.Id.Value)
                        .Select(l => new StockChange(l.VariantId, StockChangeMode.Add, sign * l.Quantity))
                        .ToList();
                    var applied = product.ApplyStock(changes, source, reference, null, now);
                    if (applied.IsFailure)
                    {
                        return applied;
                    }
                }

                await unitOfWork.SaveChangesAsync(ct).ConfigureAwait(false);
                return Result.Success();
            },
            cancellationToken: cancellationToken);
    }
}
