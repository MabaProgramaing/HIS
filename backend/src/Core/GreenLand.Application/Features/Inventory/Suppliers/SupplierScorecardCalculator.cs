using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Inventory.Suppliers.DTOs;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.Suppliers;

/// <summary>
/// Shared computation behind both GetSupplierScorecardQueryHandler (single supplier) and
/// ListSupplierScorecardsQueryHandler (ranking across all suppliers) -- kept in one place so the two
/// entry points can never drift on how a criterion is scored. Every raw row is materialized to a
/// List&lt;&gt; via ToListAsync before any GroupBy/conditional Sum/Average, per this codebase's standing
/// Npgsql-translation rule (see GetWarehouseShortagesQueryHandler/GetStockValuationQueryHandler).
/// </summary>
public static class SupplierScorecardCalculator
{
    /// <summary>Days-to-deliver threshold below which a delivery scores 100; linearly scaled to 0 at or beyond MaxScoredDays.</summary>
    private const double MaxScoredDays = 30d;

    public static async Task<IReadOnlyList<SupplierScorecardDto>> ComputeAsync(
        IApplicationDbContext dbContext, IReadOnlyCollection<Guid>? supplierIds, CancellationToken cancellationToken, Guid? facilityId = null)
    {
        var suppliersQuery = dbContext.Suppliers.AsNoTracking();

        if (supplierIds is not null)
            suppliersQuery = suppliersQuery.Where(s => supplierIds.Contains(s.Id));

        var suppliers = await suppliersQuery
            .Select(s => new { s.Id, s.Code, s.Name, s.ArabicName })
            .ToListAsync(cancellationToken);

        if (suppliers.Count == 0)
            return [];

        var ids = suppliers.Select(s => s.Id).ToList();

        var poRows = await dbContext.PurchaseOrders.AsNoTracking()
            .Where(p => ids.Contains(p.SupplierId))
            .InFacility(dbContext, facilityId, p => p.WarehouseId)
            .Select(p => new { p.Id, p.SupplierId, p.CreatedAt })
            .ToListAsync(cancellationToken);

        var poIds = poRows.Select(p => p.Id).ToList();

        var lineRows = await dbContext.PurchaseOrderLines.AsNoTracking()
            .Where(l => poIds.Contains(l.PurchaseOrderId))
            .Select(l => new { l.PurchaseOrderId, l.OrderedQuantity, l.ReceivedQuantity })
            .ToListAsync(cancellationToken);

        // A voided receipt is a delivery that, for scoring purposes, never happened: its stock went
        // back out and the PO's received quantity was restored, so counting it would credit the
        // supplier with a delivery date and price points from a document the hospital has disowned.
        var receiptRows = await dbContext.GoodsReceipts.AsNoTracking()
            .Where(r => poIds.Contains(r.PurchaseOrderId) && r.Status != GoodsReceiptStatus.Voided)
            .Select(r => new { r.Id, r.PurchaseOrderId, r.ReceivedAt })
            .ToListAsync(cancellationToken);

        var receiptIds = receiptRows.Select(r => r.Id).ToList();

        var receiptLineRows = await dbContext.GoodsReceiptLines.AsNoTracking()
            .Where(rl => receiptIds.Contains(rl.GoodsReceiptId) && rl.UnitCost != null)
            .Select(rl => new { rl.GoodsReceiptId, rl.ItemId, rl.UnitCost })
            .ToListAsync(cancellationToken);

        var poById = poRows.ToDictionary(p => p.Id);

        var linesByPo = lineRows.ToLookup(l => l.PurchaseOrderId);
        var receiptsByPo = receiptRows.ToLookup(r => r.PurchaseOrderId);
        var receiptLinesByReceipt = receiptLineRows.ToLookup(rl => rl.GoodsReceiptId);

        var results = new List<SupplierScorecardDto>();

        foreach (var supplier in suppliers)
        {
            var supplierPoIds = poRows.Where(p => p.SupplierId == supplier.Id).Select(p => p.Id).ToHashSet();

            // -- Delivery timeliness: one sample per PO that has at least one receipt, using the
            // earliest receipt against that PO (first delivery against the order).
            var deliveryDays = new List<double>();

            foreach (var poId in supplierPoIds)
            {
                var receiptsForPo = receiptsByPo[poId].ToList();
                if (receiptsForPo.Count == 0)
                    continue;

                var earliestReceipt = receiptsForPo.MinBy(r => r.ReceivedAt)!;
                var po = poById[poId];
                var days = (earliestReceipt.ReceivedAt - po.CreatedAt).TotalDays;
                deliveryDays.Add(Math.Max(0, days));
            }

            DeliveryTimelinessDto delivery = deliveryDays.Count == 0
                ? new DeliveryTimelinessDto(false, null, null, 0)
                : new DeliveryTimelinessDto(
                    true,
                    deliveryDays.Average(),
                    ScoreDeliveryDays(deliveryDays.Average()),
                    deliveryDays.Count);

            // -- Fulfillment completeness: sum(received)/sum(ordered) across all this supplier's PO lines.
            var supplierLines = supplierPoIds.SelectMany(poId => linesByPo[poId]).ToList();
            var totalOrdered = supplierLines.Sum(l => l.OrderedQuantity);
            var totalReceived = supplierLines.Sum(l => l.ReceivedQuantity);

            FulfillmentCompletenessDto fulfillment = totalOrdered <= 0
                ? new FulfillmentCompletenessDto(false, null, 0, 0)
                : new FulfillmentCompletenessDto(
                    true,
                    Math.Round(totalReceived / totalOrdered * 100m, 2),
                    totalOrdered,
                    totalReceived);

            // -- Price consistency: spread of receipt-line UnitCost per item, averaged across items with 2+ price points.
            var supplierReceiptIds = supplierPoIds.SelectMany(poId => receiptsByPo[poId]).Select(r => r.Id).ToHashSet();
            var supplierCostRows = supplierReceiptIds.SelectMany(rid => receiptLinesByReceipt[rid]).ToList();

            var itemsConsidered = supplierCostRows.Select(r => r.ItemId).Distinct().Count();

            var spreadsByItem = supplierCostRows
                .GroupBy(r => r.ItemId)
                .Where(g => g.Count() >= 2)
                .Select(g =>
                {
                    var costs = g.Select(r => r.UnitCost!.Value).ToList();
                    var min = costs.Min();
                    var max = costs.Max();
                    var avg = costs.Average();
                    return avg <= 0 ? 0m : (max - min) / avg * 100m;
                })
                .ToList();

            PriceConsistencyDto price = spreadsByItem.Count == 0
                ? new PriceConsistencyDto(false, null, 0, itemsConsidered)
                : new PriceConsistencyDto(
                    true,
                    Math.Max(0, Math.Round(100m - spreadsByItem.Average(), 2)),
                    spreadsByItem.Count,
                    itemsConsidered);

            var hasAnyActivity = delivery.HasSufficientData || fulfillment.HasSufficientData || price.HasSufficientData;

            var scores = new List<decimal>();
            if (delivery.HasSufficientData) scores.Add(delivery.Score!.Value);
            if (fulfillment.HasSufficientData) scores.Add(fulfillment.FulfillmentPercent!.Value);
            if (price.HasSufficientData) scores.Add(price.Score!.Value);

            var overall = scores.Count == 0 ? (decimal?)null : Math.Round(scores.Average(), 2);

            results.Add(new SupplierScorecardDto(
                supplier.Id,
                supplier.Code,
                supplier.Name,
                supplier.ArabicName,
                hasAnyActivity,
                delivery,
                fulfillment,
                price,
                overall));
        }

        return results;
    }

    private static int ScoreDeliveryDays(double averageDays)
    {
        if (averageDays <= 0)
            return 100;

        if (averageDays >= MaxScoredDays)
            return 0;

        return (int)Math.Round(100 * (1 - averageDays / MaxScoredDays));
    }
}
