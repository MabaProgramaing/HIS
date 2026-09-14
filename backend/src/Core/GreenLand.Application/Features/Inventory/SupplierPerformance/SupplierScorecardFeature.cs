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

        // Everything below is keyed off the orders of the period, filtered in the database. A
        // facility-bound reader scores suppliers on the orders their own site placed.
        var ordersInPeriod = dbContext.PurchaseOrders.AsNoTracking()
            .InFacility(dbContext, request.FacilityId, p => p.WarehouseId)
            .Where(p => supplierIds.Contains(p.SupplierId) && p.CreatedAt >= from && p.CreatedAt <= to);

        // Non-voided receipts of those orders: voiding takes the stock back out and restores the
        // order's received quantity, so a voided receipt contributes to nothing below.
        var receiptsInPeriod = dbContext.GoodsReceipts.AsNoTracking()
            .Where(r => r.Status != GoodsReceiptStatus.Voided)
            .Join(ordersInPeriod, r => r.PurchaseOrderId, p => p.Id, (r, p) => new { Receipt = r, p.SupplierId });

        // ---- One grouped row per supplier, per measure; nothing else leaves the database ----

        var ordersBySupplier = await ordersInPeriod
            .GroupBy(p => p.SupplierId)
            .Select(g => new { SupplierId = g.Key, Orders = g.Count() })
            .ToDictionaryAsync(x => x.SupplierId, x => x.Orders, cancellationToken);

        var orderedBySupplier = await dbContext.PurchaseOrderLines.AsNoTracking()
            .Join(ordersInPeriod, l => l.PurchaseOrderId, p => p.Id, (l, p) => new { p.SupplierId, l.OrderedQuantity })
            .GroupBy(x => x.SupplierId)
            .Select(g => new { SupplierId = g.Key, Quantity = g.Sum(x => x.OrderedQuantity) })
            .ToDictionaryAsync(x => x.SupplierId, x => x.Quantity, cancellationToken);

        // On-time: each receipt is judged against the latest date still outstanding for its order
        // (the confirmed date where there is one, the requested date otherwise). Comparing against
        // every schedule would count one late line as many. The date arithmetic is the database's:
        // the receipt's UTC calendar day against the due date, and their difference in days.
        var deliveriesBySupplier = await receiptsInPeriod
            .Select(x => new
            {
                x.SupplierId,
                x.Receipt.Id,
                ReceivedOn = DateOnly.FromDateTime(x.Receipt.ReceivedAt.UtcDateTime),
                Due = dbContext.PurchaseOrderDeliverySchedules
                    .Where(s => dbContext.PurchaseOrderLines
                        .Where(l => l.PurchaseOrderId == x.Receipt.PurchaseOrderId)
                        .Select(l => l.Id)
                        .Contains(s.PurchaseOrderLineId))
                    .Max(s => (DateOnly?)(s.ConfirmedDate ?? s.RequestedDate)),
                x.Receipt.ColdChainIntact,
                Quantity = dbContext.GoodsReceiptLines.Where(l => l.GoodsReceiptId == x.Receipt.Id).Sum(l => l.Quantity),
            })
            .GroupBy(x => x.SupplierId)
            .Select(g => new
            {
                SupplierId = g.Key,
                Receipts = g.Count(),
                OnTime = g.Count(x => x.Due != null && x.ReceivedOn <= x.Due),
                Late = g.Count(x => x.Due != null && x.ReceivedOn > x.Due),
                DelayDays = g.Sum(x => x.Due != null && x.ReceivedOn > x.Due ? x.ReceivedOn.DayNumber - x.Due.Value.DayNumber : 0),
                ColdChainFailures = g.Count(x => x.ColdChainIntact == false),
                QuantityReceived = g.Sum(x => x.Quantity),
            })
            .ToDictionaryAsync(x => x.SupplierId, cancellationToken);

        var discrepanciesBySupplier = await dbContext.ReceiptDiscrepancies.AsNoTracking()
            .Join(receiptsInPeriod, d => d.GoodsReceiptId, x => x.Receipt.Id, (d, x) => x.SupplierId)
            .GroupBy(s => s)
            .Select(g => new { SupplierId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.SupplierId, x => x.Count, cancellationToken);

        // Reversed inspections belong to receipts that were voided after inspection; the receipt
        // filter above already drops them, and this keeps the rule explicit should that ever change.
        var inspectionsBySupplier = await dbContext.QualityInspectionLines.AsNoTracking()
            .Join(dbContext.QualityInspections.AsNoTracking().Where(i => i.Status != QualityInspectionStatus.Reversed),
                l => l.QualityInspectionId, i => i.Id, (l, i) => new { i.GoodsReceiptId, l.AcceptedQuantity, l.RejectedQuantity })
            .Join(receiptsInPeriod, l => l.GoodsReceiptId, x => x.Receipt.Id, (l, x) => new { x.SupplierId, l.AcceptedQuantity, l.RejectedQuantity })
            .GroupBy(x => x.SupplierId)
            .Select(g => new
            {
                SupplierId = g.Key,
                Accepted = g.Sum(x => x.AcceptedQuantity),
                Rejected = g.Sum(x => x.RejectedQuantity),
            })
            .ToDictionaryAsync(x => x.SupplierId, cancellationToken);

        var openReturnsBySupplier = await dbContext.SupplierReturns.AsNoTracking()
            .Where(r => supplierIds.Contains(r.SupplierId) && r.Status != SupplierReturnStatus.Completed)
            .GroupBy(r => r.SupplierId)
            .Select(g => new { SupplierId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.SupplierId, x => x.Count, cancellationToken);

        // ---- One DTO per supplier from the per-supplier rows ----

        var scorecards = new List<SupplierPeriodScorecardDto>();
        var unrated = 0;

        foreach (var supplier in suppliers)
        {
            var deliveries = deliveriesBySupplier.GetValueOrDefault(supplier.Id);
            var inspections = inspectionsBySupplier.GetValueOrDefault(supplier.Id);

            var onTime = deliveries?.OnTime ?? 0;
            var late = deliveries?.Late ?? 0;
            var deliveriesJudged = onTime + late;

            var quantityOrdered = orderedBySupplier.GetValueOrDefault(supplier.Id);
            var quantityReceived = deliveries?.QuantityReceived ?? 0m;

            var accepted = inspections?.Accepted ?? 0m;
            var rejected = inspections?.Rejected ?? 0m;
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
                ordersBySupplier.GetValueOrDefault(supplier.Id), deliveries?.Receipts ?? 0, onTime, late,
                onTimePercent,
                late > 0 ? (decimal)(deliveries!.DelayDays) / late : null,
                quantityOrdered, quantityReceived, fillRatePercent,
                inspected, rejected, qualityPercent,
                discrepanciesBySupplier.GetValueOrDefault(supplier.Id),
                deliveries?.ColdChainFailures ?? 0,
                openReturnsBySupplier.GetValueOrDefault(supplier.Id),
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
