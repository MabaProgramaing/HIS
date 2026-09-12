using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.SupplierPerformance;

// ---- DTOs ------------------------------------------------------------------------------------

/// <summary>
/// One supplier's measured performance over a period (spec §28).
///
/// Every figure is derived from documents the hospital already holds — purchase orders, receipts,
/// inspections — and nothing here is stored. A scorecard that keeps its own copy of the numbers
/// drifts away from the ledger, and then two screens disagree about the same supplier with no way to
/// tell which is right.
///
/// Voided receipts and reversed inspections are left out entirely. Voiding a receipt takes its stock
/// back out and restores the order's received quantity; the inspection that judged that stock is
/// reversed with it. Neither document describes a delivery the supplier still gets credit or blame
/// for, so they contribute nothing to on-time, fill-rate, quality or discrepancy counts.
///
/// Deliberately no longer called <c>SupplierScorecardDto</c>: that name also belongs to
/// <c>Features.Inventory.Suppliers.DTOs</c>, the all-time view behind
/// <c>SupplierScorecardCalculator</c>, which answers a different question — lifetime behaviour
/// rather than behaviour this quarter. Two records of the same name in two namespaces is a trap:
/// importing the wrong one still compiles, and simply means something else.
/// </summary>
public sealed record SupplierPeriodScorecardDto(
    Guid SupplierId,
    string SupplierCode,
    string SupplierName,
    string? SupplierArabicName,
    int OrdersPlaced,
    int OrdersReceived,
    int DeliveriesOnTime,
    int DeliveriesLate,
    /// <summary>Null when nothing was delivered in the period — not zero, which would read as "always late".</summary>
    decimal? OnTimeDeliveryPercent,
    decimal? AverageDelayDays,
    decimal QuantityOrdered,
    decimal QuantityReceived,
    decimal? FillRatePercent,
    decimal QuantityInspected,
    decimal QuantityRejected,
    decimal? QualityAcceptancePercent,
    int ReceiptsWithDiscrepancies,
    int ColdChainFailures,
    int OpenSupplierReturns,
    decimal? OverallScore,
    string? Grade);

public sealed record SupplierScorecardReportDto(
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    int SuppliersRated,
    int SuppliersUnrated,
    IReadOnlyList<SupplierPeriodScorecardDto> Scorecards);

// ---- Query -----------------------------------------------------------------------------------

public sealed record GetSupplierScorecardsQuery(
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    Guid? SupplierId = null,
    decimal OnTimeWeight = 0.4m,
    decimal QualityWeight = 0.4m,
    decimal FillRateWeight = 0.2m) : IQuery<Result<SupplierScorecardReportDto>>, IRequirePermission, IInventoryFacilityScopedQuery
{
    public string PermissionCode => "inventory:suppliers:scorecard";

    /// <summary>Forced to the caller's facility by FacilityScopeBehavior where a restriction applies.</summary>
    public Guid? FacilityId { get; set; }
}

/// <summary>
/// Scores suppliers on what actually happened (spec §28).
///
/// Three measures, each answering a different question a buyer asks:
/// <b>on-time</b> — did it arrive when they said it would; <b>quality</b> — how much of it passed
/// inspection; <b>fill rate</b> — did they send what was ordered. A supplier can be excellent on one
/// and poor on another, which is why the composite is weighted rather than an average, and why every
/// component is reported alongside it.
///
/// <b>Lateness is measured against the confirmed date where there is one</b>, falling back to the
/// requested date. Judging a supplier against a date they never agreed to measures the buyer's
/// optimism, not the supplier's reliability — but a supplier who confirms a late date and then meets
/// it is still late against what was asked, which is why <c>ShipmentDelayed</c> is raised separately
/// at confirmation time.
///
/// <b>A supplier with no activity is unrated, not zero-rated.</b> Every ratio returns null rather than
/// 0 when its denominator is empty, because "no deliveries" and "no deliveries on time" look the same
/// as a number and mean opposite things.
/// </summary>
public sealed class GetSupplierScorecardsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetSupplierScorecardsQuery, Result<SupplierScorecardReportDto>>
{
    public async Task<Result<SupplierScorecardReportDto>> Handle(
        GetSupplierScorecardsQuery request, CancellationToken cancellationToken)
    {
        if (request.PeriodEnd < request.PeriodStart)
        {
            return Result.Failure<SupplierScorecardReportDto>(
                Error.Validation("Scorecard.InvalidPeriod", "The period ends before it starts."));
        }

        var totalWeight = request.OnTimeWeight + request.QualityWeight + request.FillRateWeight;

        if (totalWeight <= 0)
        {
            return Result.Failure<SupplierScorecardReportDto>(
                Error.Validation("Scorecard.InvalidWeights", "At least one measure must carry some weight."));
        }

        if (request.OnTimeWeight < 0 || request.QualityWeight < 0 || request.FillRateWeight < 0)
        {
            return Result.Failure<SupplierScorecardReportDto>(
                Error.Validation("Scorecard.InvalidWeights", "Weights cannot be negative."));
        }

        var from = new DateTimeOffset(request.PeriodStart.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        var to = new DateTimeOffset(request.PeriodEnd.ToDateTime(TimeOnly.MaxValue), TimeSpan.Zero);

        var suppliersQuery = dbContext.Suppliers.AsNoTracking().Where(s => s.IsActive);

        if (request.SupplierId is { } supplierId)
            suppliersQuery = suppliersQuery.Where(s => s.Id == supplierId);

        var suppliers = await suppliersQuery
            .Select(s => new { s.Id, s.Code, s.Name, s.ArabicName })
            .ToListAsync(cancellationToken);

        if (suppliers.Count == 0)
        {
            return Result.Success(new SupplierScorecardReportDto(
                request.PeriodStart, request.PeriodEnd, 0, 0, []));
        }

        var supplierIds = suppliers.Select(s => s.Id).ToList();

        // The period is applied in the database. This used to load every purchase order ever raised
        // against any of these suppliers and then keep the ones in range, because SQLite -- which
        // only the test fixture uses -- cannot compare DateTimeOffset in a WHERE clause. Every query
        // below is keyed off this set, so it decided the size of all of them.
        var ordersInPeriod = await dbContext.PurchaseOrders.AsNoTracking()
            // A facility-bound reader scores suppliers on the orders their own site placed.
            .InFacility(dbContext, request.FacilityId, p => p.WarehouseId)
            .Where(p => supplierIds.Contains(p.SupplierId) && p.CreatedAt >= from && p.CreatedAt <= to)
            .Select(p => new { p.Id, p.SupplierId })
            .ToListAsync(cancellationToken);

        var orderIds = ordersInPeriod.Select(p => p.Id).ToList();
        var supplierByOrder = ordersInPeriod.ToDictionary(p => p.Id, p => p.SupplierId);

        var orderLines = await dbContext.PurchaseOrderLines.AsNoTracking()
            .Where(l => orderIds.Contains(l.PurchaseOrderId))
            .Select(l => new { l.Id, l.PurchaseOrderId, l.OrderedQuantity })
            .ToListAsync(cancellationToken);

        var schedules = await dbContext.PurchaseOrderDeliverySchedules.AsNoTracking()
            .Where(s => orderLines.Select(l => l.Id).Contains(s.PurchaseOrderLineId))
            .Select(s => new { s.PurchaseOrderLineId, s.RequestedDate, s.ConfirmedDate })
            .ToListAsync(cancellationToken);

        // Filtered at the query, not after: receipt lines, discrepancies and inspections below are
        // all fetched by these receipt ids, so a voided receipt excluded here drops out of every count.
        var receipts = await dbContext.GoodsReceipts.AsNoTracking()
            .Where(r => orderIds.Contains(r.PurchaseOrderId) && r.Status != GoodsReceiptStatus.Voided)
            .Select(r => new { r.Id, r.PurchaseOrderId, r.ReceivedAt, r.ColdChainIntact })
            .ToListAsync(cancellationToken);

        var receiptIds = receipts.Select(r => r.Id).ToList();

        var receiptLines = await dbContext.GoodsReceiptLines.AsNoTracking()
            .Where(l => receiptIds.Contains(l.GoodsReceiptId))
            .Select(l => new { l.GoodsReceiptId, l.Quantity })
            .ToListAsync(cancellationToken);

        var discrepancies = await dbContext.ReceiptDiscrepancies.AsNoTracking()
            .Where(d => receiptIds.Contains(d.GoodsReceiptId))
            .Select(d => new { d.GoodsReceiptId })
            .ToListAsync(cancellationToken);

        // Reversed inspections belong to receipts that were voided after inspection; the receipt
        // filter above already drops them, and this keeps the rule explicit should that ever change.
        var inspections = await dbContext.QualityInspections.AsNoTracking()
            .Where(i => receiptIds.Contains(i.GoodsReceiptId) && i.Status != QualityInspectionStatus.Reversed)
            .Select(i => new { i.Id, i.GoodsReceiptId })
            .ToListAsync(cancellationToken);

        var inspectionLines = await dbContext.QualityInspectionLines.AsNoTracking()
            .Where(l => inspections.Select(i => i.Id).Contains(l.QualityInspectionId))
            .Select(l => new { l.QualityInspectionId, l.AcceptedQuantity, l.RejectedQuantity })
            .ToListAsync(cancellationToken);

        var supplierReturns = await dbContext.SupplierReturns.AsNoTracking()
            .Where(r => supplierIds.Contains(r.SupplierId))
            .Select(r => new { r.SupplierId, r.Status })
            .ToListAsync(cancellationToken);

        // ---- Fold everything down to one row per supplier ----

        var scorecards = new List<SupplierPeriodScorecardDto>();
        var unrated = 0;

        var receiptQuantityById = receiptLines
            .GroupBy(l => l.GoodsReceiptId)
            .ToDictionary(g => g.Key, g => g.Sum(l => l.Quantity));

        var inspectionByReceipt = inspections.ToDictionary(i => i.Id, i => i.GoodsReceiptId);

        foreach (var supplier in suppliers)
        {
            var theirOrders = ordersInPeriod.Where(o => o.SupplierId == supplier.Id).Select(o => o.Id).ToHashSet();
            var theirLines = orderLines.Where(l => theirOrders.Contains(l.PurchaseOrderId)).ToList();
            var theirLineIds = theirLines.Select(l => l.Id).ToHashSet();
            var theirReceipts = receipts.Where(r => theirOrders.Contains(r.PurchaseOrderId)).ToList();

            // On-time: each receipt is judged against the earliest date still outstanding for its
            // order. Comparing against every schedule would count one late line as many.
            var dueByOrder = theirLines
                .Join(schedules.Where(s => theirLineIds.Contains(s.PurchaseOrderLineId)),
                    l => l.Id, s => s.PurchaseOrderLineId, (l, s) => new { l.PurchaseOrderId, Due = s.ConfirmedDate ?? s.RequestedDate })
                .GroupBy(x => x.PurchaseOrderId)
                .ToDictionary(g => g.Key, g => g.Max(x => x.Due));

            var onTime = 0;
            var late = 0;
            var delayDays = new List<int>();

            foreach (var receipt in theirReceipts)
            {
                if (!dueByOrder.TryGetValue(receipt.PurchaseOrderId, out var due))
                    continue;

                var receivedOn = DateOnly.FromDateTime(receipt.ReceivedAt.UtcDateTime);

                if (receivedOn <= due)
                {
                    onTime++;
                }
                else
                {
                    late++;
                    delayDays.Add(receivedOn.DayNumber - due.DayNumber);
                }
            }

            var deliveriesJudged = onTime + late;

            var quantityOrdered = theirLines.Sum(l => l.OrderedQuantity);
            var quantityReceived = theirReceipts.Sum(r => receiptQuantityById.GetValueOrDefault(r.Id));

            var theirReceiptIds = theirReceipts.Select(r => r.Id).ToHashSet();

            var theirInspectionLines = inspectionLines
                .Where(l => inspectionByReceipt.TryGetValue(l.QualityInspectionId, out var receiptId)
                            && theirReceiptIds.Contains(receiptId))
                .ToList();

            var accepted = theirInspectionLines.Sum(l => l.AcceptedQuantity);
            var rejected = theirInspectionLines.Sum(l => l.RejectedQuantity);
            var inspected = accepted + rejected;

            var onTimePercent = deliveriesJudged > 0 ? onTime * 100m / deliveriesJudged : (decimal?)null;
            var qualityPercent = inspected > 0 ? accepted * 100m / inspected : (decimal?)null;

            // Capped at 100: over-delivery is a different problem from under-delivery, and letting it
            // inflate the score would let a supplier offset short shipments by over-shipping elsewhere.
            var fillRatePercent = quantityOrdered > 0
                ? Math.Min(100m, quantityReceived * 100m / quantityOrdered)
                : (decimal?)null;

            var (score, grade) = ComputeScore(
                onTimePercent, qualityPercent, fillRatePercent,
                request.OnTimeWeight, request.QualityWeight, request.FillRateWeight);

            if (score is null)
                unrated++;

            scorecards.Add(new SupplierPeriodScorecardDto(
                supplier.Id, supplier.Code, supplier.Name, supplier.ArabicName,
                theirOrders.Count, theirReceipts.Count, onTime, late,
                onTimePercent,
                delayDays.Count > 0 ? (decimal)delayDays.Average() : null,
                quantityOrdered, quantityReceived, fillRatePercent,
                inspected, rejected, qualityPercent,
                discrepancies.Count(d => theirReceiptIds.Contains(d.GoodsReceiptId)),
                theirReceipts.Count(r => r.ColdChainIntact == false),
                supplierReturns.Count(r => r.SupplierId == supplier.Id && r.Status != SupplierReturnStatus.Completed),
                score, grade));
        }

        var ordered = scorecards
            .OrderByDescending(s => s.OverallScore ?? -1m)
            .ThenBy(s => s.SupplierName)
            .ToList();

        return Result.Success(new SupplierScorecardReportDto(
            request.PeriodStart, request.PeriodEnd, ordered.Count - unrated, unrated, ordered));
    }

    /// <summary>
    /// Weighted composite over whichever measures have data.
    ///
    /// Missing measures are excluded and the weights renormalised over what remains, rather than
    /// scored as zero. A supplier whose goods have not been inspected yet has not failed inspection,
    /// and treating the absence as a failure would rank a new supplier below a genuinely bad one.
    /// With nothing measurable at all the score is null — unrated, which is honest.
    /// </summary>
    private static (decimal? Score, string? Grade) ComputeScore(
        decimal? onTimePercent,
        decimal? qualityPercent,
        decimal? fillRatePercent,
        decimal onTimeWeight,
        decimal qualityWeight,
        decimal fillRateWeight)
    {
        var weighted = 0m;
        var appliedWeight = 0m;

        foreach (var (value, weight) in new[]
                 {
                     (onTimePercent, onTimeWeight),
                     (qualityPercent, qualityWeight),
                     (fillRatePercent, fillRateWeight),
                 })
        {
            if (value is not { } measure || weight <= 0)
                continue;

            weighted += measure * weight;
            appliedWeight += weight;
        }

        if (appliedWeight <= 0)
            return (null, null);

        var score = Math.Round(weighted / appliedWeight, 2);

        var grade = score switch
        {
            >= 95m => "A",
            >= 85m => "B",
            >= 70m => "C",
            >= 50m => "D",
            _ => "E",
        };

        return (score, grade);
    }
}
