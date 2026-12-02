using System.Globalization;
using SouqSharm.Listings.Application.Abstractions;
using SouqSharm.Listings.Domain.Errors;
using SouqSharm.Listings.Domain.Products;
using SouqSharm.SharedKernel.Messaging;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Listings.Application.Stock;

/// <summary>
/// POST /api/merchant/stock/file: a CSV with "sku,quantity" per line (header optional, ';' also accepted).
/// The quantities are counts (Set). Read here, applied by <see cref="UpdateStockCommand"/> with source File.
/// </summary>
public sealed record ImportStockFileCommand(Guid MerchantId, string FileName, string Content) : ICommand<StockUpdateResult>;

/// <summary>Pulls quantities from an external inventory source for one store (scheduled job or team button).</summary>
public sealed record SyncInventoryCommand(Guid StoreId, string SourceName) : ICommand<StockUpdateResult>;

internal sealed class ImportStockFileHandler(ICommandHandler<UpdateStockCommand, StockUpdateResult> update)
    : ICommandHandler<ImportStockFileCommand, StockUpdateResult>
{
    public const int MaxLines = 5000;

    public Task<Result<StockUpdateResult>> HandleAsync(ImportStockFileCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var lines = StockCsv.Parse(command.Content, MaxLines);
        if (lines.IsFailure)
        {
            return Task.FromResult(Result.Failure<StockUpdateResult>(lines.Error));
        }

        return update.HandleAsync(
            new UpdateStockCommand(command.MerchantId, null, StockSource.File, command.FileName, lines.Value),
            cancellationToken);
    }
}

internal sealed class SyncInventoryHandler(
    IEnumerable<IInventorySource> sources,
    ICommandHandler<UpdateStockCommand, StockUpdateResult> update) : ICommandHandler<SyncInventoryCommand, StockUpdateResult>
{
    public async Task<Result<StockUpdateResult>> HandleAsync(SyncInventoryCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var source = sources.FirstOrDefault(s => string.Equals(s.Name, command.SourceName, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException($"No inventory source named '{command.SourceName}' is registered.");

        var levels = await source.ReadAsync(command.StoreId, cancellationToken).ConfigureAwait(false);
        var lines = levels.Select(l => new StockLineInput(null, null, l.Sku, StockChangeMode.Set, l.Quantity)).ToList();

        return await update.HandleAsync(
            new UpdateStockCommand(null, command.StoreId, StockSource.Integration, source.Name, lines),
            cancellationToken).ConfigureAwait(false);
    }
}

internal static class StockCsv
{
    public static Result<IReadOnlyList<StockLineInput>> Parse(string? content, int maxLines)
    {
        var result = new List<StockLineInput>();
        var rows = (content ?? string.Empty).Split('\n');
        for (var i = 0; i < rows.Length; i++)
        {
            var row = rows[i].Trim().TrimEnd('\r');
            if (row.Length == 0)
            {
                continue;
            }

            var cells = row.Split(row.Contains(';', StringComparison.Ordinal) ? ';' : ',');
            if (cells.Length < 2)
            {
                return ListingErrors.StockFileInvalid(i + 1);
            }

            if (!int.TryParse(cells[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var quantity))
            {
                if (result.Count == 0 && i == FirstNonEmpty(rows))
                {
                    continue; // header row
                }

                return ListingErrors.StockFileInvalid(i + 1);
            }

            if (quantity < 0 || string.IsNullOrWhiteSpace(cells[0]) || result.Count >= maxLines)
            {
                return ListingErrors.StockFileInvalid(i + 1);
            }

            result.Add(new StockLineInput(null, null, cells[0].Trim(), StockChangeMode.Set, quantity));
        }

        return result.Count == 0 ? ListingErrors.StockNoLines : result;
    }

    private static int FirstNonEmpty(string[] rows) => Array.FindIndex(rows, r => r.Trim().Length > 0);
}
