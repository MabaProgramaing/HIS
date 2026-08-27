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
    bool HasKnownCost);

public sealed record StockValuationSummaryDto(
    int TotalRows,
    int RowsWithKnownCost,
    int RowsWithUnknownCost,
    decimal TotalEstimatedValue);

/// <summary>
/// This report is an approximation, not true costing: each line's UnitCost is the most recent
/// GoodsReceiptLine.UnitCost recorded for that item (the actual price paid when goods physically
/// arrived, preferred over PurchaseOrderLine.UnitCost which is only the agreed/quoted price),
/// multiplied by current on-hand quantity. It does not track FIFO/weighted-average cost layers, so
/// it does not reflect cost changes across multiple receipts of stock still on hand. Lines for items
/// with no recorded receipt cost show UnitCost/EstimatedValue as null and HasKnownCost=false rather
/// than defaulting to zero, which would silently understate total value.
/// </summary>
public sealed record StockValuationReportDto(
    StockValuationSummaryDto Summary,
    IReadOnlyList<StockValuationLineDto> Lines,
    bool IsApproximate,
    string ApproximationNote)
{
    public static StockValuationReportDto Create(StockValuationSummaryDto summary, IReadOnlyList<StockValuationLineDto> lines) =>
        new(
            summary,
            lines,
            true,
            "Approximate valuation: last known unit cost (from the most recent goods receipt) x current on-hand quantity. " +
            "This is not true FIFO or weighted-average costing and does not track historical cost layers. " +
            "Items with no recorded receipt cost are shown with an unknown cost rather than assumed to be zero.");
}
