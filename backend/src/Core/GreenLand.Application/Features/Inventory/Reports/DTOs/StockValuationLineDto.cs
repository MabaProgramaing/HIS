using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Features.Inventory.Reports.DTOs;

public sealed record StockValuationLineDto(
    Guid ItemId,
    string ItemCode,
    string ItemName,
    string? ItemArabicName,
    Guid WarehouseId,
    string WarehouseCode,
    string WarehouseName,
    string? WarehouseArabicName,
    decimal QuantityOnHand,
    decimal? UnitCost,
    decimal? EstimatedValue,
    bool HasKnownCost,
    CostMethod? CostMethod);

public sealed record StockValuationSummaryDto(
    int TotalRows,
    int RowsWithKnownCost,
    int RowsWithUnknownCost,
    decimal TotalEstimatedValue,
    int RowsOnWeightedAverage,
    int RowsOnLastReceiptPrice);

/// <summary>
/// Values stock at the maintained weighted-average cost per item and warehouse (spec §25.1), which
/// is the figure the ledger itself was costed at. Each line says which basis produced its number:
///
/// - <see cref="CostMethod.WeightedAverage"/> — the running average maintained by
///   <c>InventoryCostProjector</c>. This is true costing: it reflects every receipt that contributed
///   to the stock still on hand, and it does not change retroactively when a later purchase is made
///   at a different price (spec §34).
/// - <see cref="CostMethod.ReceiptCost"/> — a fallback for items received before costing existed,
///   which therefore have no cost state yet. These use the most recent recorded goods-receipt price,
///   the old behaviour, and they are counted separately in the summary so the reader can see how
///   much of the total rests on it. The count falls to zero on its own as stock turns over.
///
/// Lines for items with no recorded cost at all show a null cost and <c>HasKnownCost=false</c>
/// rather than defaulting to zero, which would silently understate the total.
/// </summary>
public sealed record StockValuationReportDto(
    StockValuationSummaryDto Summary,
    IReadOnlyList<StockValuationLineDto> Lines,
    bool IsApproximate,
    string ApproximationNote)
{
    public static StockValuationReportDto Create(StockValuationSummaryDto summary, IReadOnlyList<StockValuationLineDto> lines)
    {
        // Only still approximate to the extent that some lines fall back to the last receipt price.
        // When every line is on the weighted average, the report is exact and says so.
        var approximate = summary.RowsOnLastReceiptPrice > 0;

        var note = approximate
            ? $"Weighted-average costing (spec §25.1). {summary.RowsOnWeightedAverage} line(s) use the "
              + $"maintained average; {summary.RowsOnLastReceiptPrice} line(s) predate costing and fall back "
              + "to the most recent goods-receipt price. Items with no recorded cost are shown as unknown "
              + "rather than assumed to be zero."
            : "Weighted-average costing (spec §25.1). Every valued line uses the maintained average cost. "
              + "Items with no recorded cost are shown as unknown rather than assumed to be zero.";

        return new StockValuationReportDto(summary, lines, approximate, note);
    }
}
