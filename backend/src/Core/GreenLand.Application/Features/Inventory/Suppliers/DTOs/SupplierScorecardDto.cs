namespace GreenLand.Application.Features.Inventory.Suppliers.DTOs;

/// <summary>
/// Delivery timeliness criterion: average days between a PurchaseOrder's CreatedAt (the timestamp the
/// order was placed -- PurchaseOrder has no separate SubmittedAt field, so CreatedAt is the closest
/// available "when it was sent" marker, matching the same choice GetWarehouseShortagesQueryHandler
/// already makes when ranking supplier purchase history) and each linked GoodsReceipt's ReceivedAt,
/// across every PO of this supplier's that received at least one GoodsReceipt. Scored 0-100 against a
/// documented threshold, not a raw day count, so it's directly comparable/sortable across suppliers.
/// Voided receipts are not deliveries and are excluded before any of this is computed.
/// </summary>
public sealed record DeliveryTimelinessDto(
    bool HasSufficientData,
    double? AverageDaysToDeliver,
    int? Score,
    int CompletedDeliveryCount);

/// <summary>
/// Order fulfillment completeness criterion: sum(ReceivedQuantity) / sum(OrderedQuantity) across all of
/// the supplier's PO lines, expressed as a percentage. ReceivedQuantity is PurchaseOrderLine's own
/// running total (the authoritative field RecordReceipt maintains), not re-derived from GoodsReceiptLine
/// sums, so it stays consistent with whatever the PO's own status/remaining-quantity logic already uses.
/// </summary>
public sealed record FulfillmentCompletenessDto(
    bool HasSufficientData,
    decimal? FulfillmentPercent,
    decimal TotalOrderedQuantity,
    decimal TotalReceivedQuantity);

/// <summary>
/// Price consistency criterion: for each item this supplier has more than one recorded
/// GoodsReceiptLine.UnitCost for, the spread (max - min) as a percentage of the average cost; the
/// criterion's overall score is 100 minus the average of those per-item spread percentages (capped at
/// 0), so a supplier who always charges the same price for a given item scores 100. Receipt-line cost is
/// used (what was actually paid), not PurchaseOrderLine.UnitCost (only quoted), matching Phase 7's stock
/// valuation report's choice. Lines on voided receipts are not price points. A supplier with no items
/// having 2+ priced receipts is flagged HasSufficientData=false rather than shown a fabricated 0 or 100.
/// </summary>
public sealed record PriceConsistencyDto(
    bool HasSufficientData,
    decimal? Score,
    int ItemsWithMultiplePricePoints,
    int ItemsConsidered);

/// <summary>
/// Overall score is the average of whichever of the 3 criteria have HasSufficientData=true; null when
/// none do. This is a live-computed report, not a persisted entity -- see doc.md Phase 9 entry for why
/// (no stored SupplierEvaluation: every criterion is cheap to recompute from existing tables and a
/// snapshot would risk going stale the moment a new PO/receipt posts, which conflicts with the
/// no-fabricated/no-stale-data discipline already applied to the Phase 7 valuation report).
/// </summary>
public sealed record SupplierScorecardDto(
    Guid SupplierId,
    string SupplierCode,
    string SupplierName,
    string? SupplierArabicName,
    bool HasAnyCompletedActivity,
    DeliveryTimelinessDto DeliveryTimeliness,
    FulfillmentCompletenessDto FulfillmentCompleteness,
    PriceConsistencyDto PriceConsistency,
    decimal? OverallScore);
