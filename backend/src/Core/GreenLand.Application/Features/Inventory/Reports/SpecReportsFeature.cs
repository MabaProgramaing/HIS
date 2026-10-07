using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.Reports;

// ================================================================================================
// Stock Aging (spec §38)
// ================================================================================================

public sealed record StockAgingBucketDto(string Label, decimal Quantity, decimal? Value);

public sealed record StockAgingLineDto(
    Guid ItemId,
    string ItemCode,
    string ItemName,
    string? ItemArabicName,
    Guid WarehouseId,
    string WarehouseCode,
    string WarehouseName,
    decimal QuantityOnHand,
    decimal? UnitCost,
    decimal? TotalValue,
    int OldestReceiptAgeDays,
    IReadOnlyList<StockAgingBucketDto> Buckets);

public sealed record StockAgingReportDto(
    IReadOnlyList<StockAgingLineDto> Lines,
    decimal TotalValue,
    decimal ValueOverNinetyDays);

/// <summary>
/// How long stock has been sitting, and what that stock is worth (spec §38 "Stock Aging: age of
/// stock and associated value").
///
/// Age is measured from the receipts that brought the quantity in, oldest first: a warehouse holding
/// 100 units that received 60 last week and 40 a year ago has an aging problem in the 40, and a
/// single average age would hide it.
///
/// Value uses the weighted-average cost from §25. Lines for items never received at a recorded price
/// report a null value rather than zero, so the total is honest about what it excludes.
/// </summary>
public sealed record GetStockAgingQuery(Guid? WarehouseId)
    : IQuery<Result<StockAgingReportDto>>, IRequirePermission, IInventoryFacilityScopedQuery
{
    public string PermissionCode => "inventory:cost:view";

    /// <summary>Forced to the caller's facility by FacilityScopeBehavior where a restriction applies.</summary>
    public Guid? FacilityId { get; set; }
}

public sealed class GetStockAgingQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetStockAgingQuery, Result<StockAgingReportDto>>
{
    /// <summary>
    /// Upper bounds in days. Thirty and ninety are the ordinary review points; beyond a year, stock
    /// that has not moved is a write-off conversation rather than an aging one.
    /// </summary>
    private static readonly (string Label, int MaxDays)[] Buckets =
    [
        ("0-30", 30), ("31-90", 90), ("91-180", 180), ("181-365", 365), ("365+", int.MaxValue),
    ];

    public async Task<Result<StockAgingReportDto>> Handle(GetStockAgingQuery request, CancellationToken cancellationToken)
    {
        var balanceQuery = dbContext.StockBalances.AsNoTracking()
            .Where(b => b.QuantityOnHand > 0)
            .InFacility(dbContext, request.FacilityId, b => b.WarehouseId);

        if (request.WarehouseId is { } warehouseId)
            balanceQuery = balanceQuery.Where(b => b.WarehouseId == warehouseId);

        var balances = await balanceQuery
            .GroupBy(b => new { b.ItemId, b.WarehouseId })
            .Select(g => new { g.Key.ItemId, g.Key.WarehouseId, QuantityOnHand = g.Sum(b => b.QuantityOnHand) })
            .ToDictionaryAsync(b => (b.ItemId, b.WarehouseId), b => b.QuantityOnHand, cancellationToken);

        if (balances.Count == 0)
            return Result.Success(new StockAgingReportDto([], 0m, 0m));

        var itemIds = balances.Keys.Select(k => k.ItemId).Distinct().ToList();
        var warehouseIds = balances.Keys.Select(k => k.WarehouseId).Distinct().ToList();

        // Inbound movements, oldest first, so quantity can be aged against the receipts that
        // actually brought it in rather than against a single arbitrary date. The rows themselves are
        // what the bucket walk below consumes, so they are fetched -- but only the inbound, non-status
        // ones, already in order, rather than every movement of the scope.
        var receipts = (await dbContext.InventoryTransactions.AsNoTracking()
                .Where(t => itemIds.Contains(t.ItemId) && warehouseIds.Contains(t.WarehouseId))
                .Where(t => InventoryTransaction.InboundTypes.Contains(t.Type) && !InventoryTransaction.StatusMoveTypes.Contains(t.Type))
                .OrderBy(t => t.CreatedAt)
                .Select(t => new { t.ItemId, t.WarehouseId, t.Quantity, t.CreatedAt })
                .ToListAsync(cancellationToken))
            .GroupBy(t => (t.ItemId, t.WarehouseId))
            .ToDictionary(g => g.Key, g => g.Select(t => (t.Quantity, t.CreatedAt)).ToList());

        var items = await dbContext.Items.AsNoTracking()
            .Where(i => itemIds.Contains(i.Id))
            .Select(i => new { i.Id, i.Code, i.Name, i.ArabicName })
            .ToDictionaryAsync(i => i.Id, cancellationToken);

        var warehouses = await dbContext.Warehouses.AsNoTracking()
            .Where(w => warehouseIds.Contains(w.Id))
            .Select(w => new { w.Id, w.Code, w.Name })
            .ToDictionaryAsync(w => w.Id, cancellationToken);

        var costs = (await dbContext.ItemCostStates.AsNoTracking()
                .Where(c => itemIds.Contains(c.ItemId) && c.AverageUnitCost > 0)
                .Select(c => new { c.ItemId, c.WarehouseId, c.AverageUnitCost })
                .ToListAsync(cancellationToken))
            .ToDictionary(c => (c.ItemId, c.WarehouseId), c => c.AverageUnitCost);

        var now = DateTimeOffset.UtcNow;
        var lines = new List<StockAgingLineDto>();

        foreach (var (key, quantity) in balances)
        {
            if (!items.TryGetValue(key.ItemId, out var item) || !warehouses.TryGetValue(key.WarehouseId, out var warehouse))
                continue;

            decimal? unitCost = costs.TryGetValue(key, out var cost) ? cost : null;

            // Walk the receipts newest-first and attribute the on-hand quantity to them: what is on
            // the shelf came from the most recent arrivals unless there is more on hand than they
            // brought, in which case the remainder is genuinely older stock.
            var history = receipts.GetValueOrDefault(key) ?? [];
            var remaining = quantity;
            var byBucket = Buckets.ToDictionary(b => b.Label, _ => 0m);
            var oldestAgeDays = 0;

            foreach (var (receivedQuantity, receivedAt) in history.OrderByDescending(h => h.CreatedAt))
            {
                if (remaining <= 0)
                    break;

                var attributed = Math.Min(remaining, receivedQuantity);
                var ageDays = (int)(now - receivedAt).TotalDays;
                var bucket = Buckets.First(b => ageDays <= b.MaxDays);

                byBucket[bucket.Label] += attributed;
                remaining -= attributed;
                oldestAgeDays = Math.Max(oldestAgeDays, ageDays);
            }

            // Quantity no receipt accounts for -- an opening balance loaded before the ledger, or a
            // positive adjustment. Aged into the oldest bucket rather than dropped, since unexplained
            // stock is exactly what an aging report is meant to surface.
            if (remaining > 0)
                byBucket["365+"] += remaining;

            lines.Add(new StockAgingLineDto(
                key.ItemId, item.Code, item.Name, item.ArabicName,
                key.WarehouseId, warehouse.Code, warehouse.Name,
                quantity, unitCost, unitCost * quantity, oldestAgeDays,
                Buckets
                    .Select(b => new StockAgingBucketDto(b.Label, byBucket[b.Label], unitCost * byBucket[b.Label]))
                    .ToList()));
        }

        var ordered = lines.OrderByDescending(l => l.OldestReceiptAgeDays).ThenBy(l => l.ItemCode).ToList();

        var overNinety = ordered.Sum(l => l.Buckets
            .Where(b => b.Label is "91-180" or "181-365" or "365+")
            .Sum(b => b.Value ?? 0m));

        return Result.Success(new StockAgingReportDto(
            ordered, ordered.Sum(l => l.TotalValue ?? 0m), overNinety));
    }
}

// ================================================================================================
// Inventory Turnover (spec §38)
// ================================================================================================

public sealed record InventoryTurnoverLineDto(
    Guid ItemId,
    string ItemCode,
    string ItemName,
    string? ItemArabicName,
    Guid? CategoryId,
    string? CategoryName,
    decimal ConsumedQuantity,
    decimal AverageStockOnHand,
    decimal? TurnoverRatio,
    decimal? DaysOfStockRemaining);

public sealed record InventoryTurnoverReportDto(
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    IReadOnlyList<InventoryTurnoverLineDto> Lines);

/// <summary>
/// How many times stock turned over in a period (spec §38 "Inventory Turnover by item/category/
/// facility").
///
/// The ratio is consumption divided by average stock held. A null ratio means the denominator was
/// zero -- the item was not stocked in the period at all -- which is a different statement from a
/// turnover of zero, and reporting the two the same way would let dead stock hide among items the
/// hospital simply does not carry.
/// </summary>
public sealed record GetInventoryTurnoverQuery(Guid? WarehouseId, DateOnly PeriodStart, DateOnly PeriodEnd)
    : IQuery<Result<InventoryTurnoverReportDto>>, IRequirePermission, IInventoryFacilityScopedQuery
{
    public string PermissionCode => "inventory:reports:read";

    /// <summary>Forced to the caller's facility by FacilityScopeBehavior where a restriction applies.</summary>
    public Guid? FacilityId { get; set; }
}

public sealed class GetInventoryTurnoverQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetInventoryTurnoverQuery, Result<InventoryTurnoverReportDto>>
{
    public async Task<Result<InventoryTurnoverReportDto>> Handle(
        GetInventoryTurnoverQuery request, CancellationToken cancellationToken)
    {
        if (request.PeriodEnd < request.PeriodStart)
        {
            return Result.Failure<InventoryTurnoverReportDto>(
                Error.Validation("Reports.InvalidPeriod", "The period ends before it starts."));
        }

        var from = new DateTimeOffset(request.PeriodStart.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        var to = new DateTimeOffset(request.PeriodEnd.ToDateTime(TimeOnly.MaxValue), TimeSpan.Zero);

        var transactionQuery = dbContext.InventoryTransactions.AsNoTracking()
            .InFacility(dbContext, request.FacilityId, t => t.WarehouseId);

        if (request.WarehouseId is { } warehouseId)
            transactionQuery = transactionQuery.Where(t => t.WarehouseId == warehouseId);

        // Filtered and totalled in the database. This used to read the whole InventoryTransactions
        // table and then keep the period, and only issues within it were ever used.
        var consumedByItem = await transactionQuery
            .Where(t => t.Type == InventoryTransactionType.Issue && t.CreatedAt >= from && t.CreatedAt <= to)
            .GroupBy(t => t.ItemId)
            .Select(g => new { ItemId = g.Key, Total = g.Sum(t => t.Quantity) })
            .ToDictionaryAsync(g => g.ItemId, g => g.Total, cancellationToken);

        var balanceQuery = dbContext.StockBalances.AsNoTracking()
            .InFacility(dbContext, request.FacilityId, b => b.WarehouseId);

        if (request.WarehouseId is { } wid)
            balanceQuery = balanceQuery.Where(b => b.WarehouseId == wid);

        var onHandByItem = await balanceQuery
            .GroupBy(b => b.ItemId)
            .Select(g => new { ItemId = g.Key, OnHand = g.Sum(b => b.QuantityOnHand) })
            .ToDictionaryAsync(b => b.ItemId, b => b.OnHand, cancellationToken);

        var itemIds = consumedByItem.Keys.Union(onHandByItem.Keys).Distinct().ToList();

        if (itemIds.Count == 0)
            return Result.Success(new InventoryTurnoverReportDto(request.PeriodStart, request.PeriodEnd, []));

        var items = await dbContext.Items.AsNoTracking()
            .Where(i => itemIds.Contains(i.Id))
            .Select(i => new { i.Id, i.Code, i.Name, i.ArabicName, i.CategoryId })
            .ToListAsync(cancellationToken);

        var categoryIds = items.Select(i => i.CategoryId).Distinct().ToList();

        var categories = await dbContext.ItemCategories.AsNoTracking()
            .Where(c => categoryIds.Contains(c.Id))
            .Select(c => new { c.Id, c.Name })
            .ToDictionaryAsync(c => c.Id, cancellationToken);

        var days = Math.Max(1, request.PeriodEnd.DayNumber - request.PeriodStart.DayNumber + 1);

        var lines = items
            .Select(item =>
            {
                var consumed = consumedByItem.GetValueOrDefault(item.Id);
                var onHand = onHandByItem.GetValueOrDefault(item.Id);

                // Null rather than zero when nothing was held: "not stocked" and "stocked but never
                // moved" are different findings, and only the second is a dead-stock problem.
                decimal? ratio = onHand > 0 ? Math.Round(consumed / onHand, 4) : null;

                decimal? daysRemaining = consumed > 0
                    ? Math.Round(onHand / (consumed / days), 1)
                    : null;

                return new InventoryTurnoverLineDto(
                    item.Id, item.Code, item.Name, item.ArabicName,
                    item.CategoryId, categories.GetValueOrDefault(item.CategoryId)?.Name,
                    consumed, onHand, ratio, daysRemaining);
            })
            .OrderByDescending(l => l.TurnoverRatio ?? -1m)
            .ThenBy(l => l.ItemCode)
            .ToList();

        return Result.Success(new InventoryTurnoverReportDto(request.PeriodStart, request.PeriodEnd, lines));
    }
}

// ================================================================================================
// Purchase Analysis (spec §38)
// ================================================================================================

public sealed record PurchaseAnalysisLineDto(
    Guid SupplierId,
    string SupplierName,
    string? SupplierArabicName,
    int OrderCount,
    int LineCount,
    decimal OrderedQuantity,
    decimal ReceivedQuantity,
    decimal TotalValue,
    decimal? AverageUnitPrice,
    double? AverageLeadTimeDays,
    int LinesWithPriceVariance);

public sealed record PurchaseAnalysisReportDto(
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    IReadOnlyList<PurchaseAnalysisLineDto> Lines,
    decimal TotalValue);

/// <summary>
/// What was bought, from whom, at what price and how quickly (spec §38 "Purchase Analysis: by
/// supplier, category, item, period, price and lead time").
///
/// Lead time here is measured rather than configured: the days between an order being approved and
/// goods arriving against it. That is the figure worth reporting, because the number on the supplier
/// record is what was promised.
/// </summary>
public sealed record GetPurchaseAnalysisQuery(DateOnly PeriodStart, DateOnly PeriodEnd, Guid? SupplierId)
    : IQuery<Result<PurchaseAnalysisReportDto>>, IRequirePermission
{
    public string PermissionCode => "inventory:cost:view";
}

public sealed class GetPurchaseAnalysisQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetPurchaseAnalysisQuery, Result<PurchaseAnalysisReportDto>>
{
    public async Task<Result<PurchaseAnalysisReportDto>> Handle(
        GetPurchaseAnalysisQuery request, CancellationToken cancellationToken)
    {
        if (request.PeriodEnd < request.PeriodStart)
        {
            return Result.Failure<PurchaseAnalysisReportDto>(
                Error.Validation("Reports.InvalidPeriod", "The period ends before it starts."));
        }

        var from = new DateTimeOffset(request.PeriodStart.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        var to = new DateTimeOffset(request.PeriodEnd.ToDateTime(TimeOnly.MaxValue), TimeSpan.Zero);

        var orderQuery = dbContext.PurchaseOrders.AsNoTracking();

        if (request.SupplierId is { } supplierId)
            orderQuery = orderQuery.Where(o => o.SupplierId == supplierId);

        // The period is a WHERE, not a filter over every order ever raised; the per-supplier figures
        // are grouped sums in the database. One row per order does come back -- its creation and
        // first-receipt dates -- because the lead time is an average of per-order differences.
        var ordersInPeriod = orderQuery.Where(o => o.CreatedAt >= from && o.CreatedAt <= to);

        var orders = await ordersInPeriod
            .Select(o => new
            {
                o.Id,
                o.SupplierId,
                o.CreatedAt,
                FirstReceiptAt = dbContext.GoodsReceipts
                    .Where(r => r.PurchaseOrderId == o.Id)
                    .Min(r => (DateTimeOffset?)r.ReceivedAt),
            })
            .ToListAsync(cancellationToken);

        if (orders.Count == 0)
            return Result.Success(new PurchaseAnalysisReportDto(request.PeriodStart, request.PeriodEnd, [], 0m));

        var totalsBySupplier = await dbContext.PurchaseOrderLines.AsNoTracking()
            .Join(ordersInPeriod, l => l.PurchaseOrderId, o => o.Id, (l, o) => new
            {
                o.SupplierId, l.OrderedQuantity, l.ReceivedQuantity, l.UnitCost, l.HasPriceVariance,
            })
            .GroupBy(x => x.SupplierId)
            .Select(g => new
            {
                SupplierId = g.Key,
                LineCount = g.Count(),
                OrderedQuantity = g.Sum(x => x.OrderedQuantity),
                ReceivedQuantity = g.Sum(x => x.ReceivedQuantity),
                TotalValue = g.Sum(x => x.UnitCost > 0 ? x.OrderedQuantity * x.UnitCost.Value : 0m),
                ValuedQuantity = g.Sum(x => x.UnitCost > 0 ? x.OrderedQuantity : 0m),
                LinesWithPriceVariance = g.Count(x => x.HasPriceVariance),
            })
            .ToDictionaryAsync(t => t.SupplierId, cancellationToken);

        var supplierIds = orders.Select(o => o.SupplierId).Distinct().ToList();

        var suppliers = await dbContext.Suppliers.AsNoTracking()
            .Where(s => supplierIds.Contains(s.Id))
            .Select(s => new { s.Id, s.Name, s.ArabicName })
            .ToDictionaryAsync(s => s.Id, cancellationToken);

        var result = orders
            .GroupBy(o => o.SupplierId)
            .Select(g =>
            {
                var totals = totalsBySupplier.GetValueOrDefault(g.Key);
                var totalValue = totals?.TotalValue ?? 0m;
                var valuedQuantity = totals?.ValuedQuantity ?? 0m;

                // Measured lead time: order creation to the first receipt against it.
                var leadTimes = g
                    .Where(o => o.FirstReceiptAt is not null)
                    .Select(o => (o.FirstReceiptAt!.Value - o.CreatedAt).TotalDays)
                    .Where(d => d >= 0)
                    .ToList();

                var supplier = suppliers.GetValueOrDefault(g.Key);

                return new PurchaseAnalysisLineDto(
                    g.Key, supplier?.Name ?? "-", supplier?.ArabicName,
                    g.Count(), totals?.LineCount ?? 0,
                    totals?.OrderedQuantity ?? 0m, totals?.ReceivedQuantity ?? 0m,
                    Math.Round(totalValue, 4),
                    // Weighted by quantity: a single large line should move the average more than a
                    // small one, which a mean of the unit prices would not do.
                    valuedQuantity > 0 ? Math.Round(totalValue / valuedQuantity, 4) : null,
                    leadTimes.Count > 0 ? Math.Round(leadTimes.Average(), 1) : null,
                    totals?.LinesWithPriceVariance ?? 0);
            })
            .OrderByDescending(l => l.TotalValue)
            .ToList();

        return Result.Success(new PurchaseAnalysisReportDto(
            request.PeriodStart, request.PeriodEnd, result, result.Sum(l => l.TotalValue)));
    }
}

// ================================================================================================
// Open Commitments (spec §38)
// ================================================================================================

public sealed record OpenCommitmentDto(
    string DocumentType,
    Guid DocumentId,
    string Number,
    string Status,
    Guid? SupplierId,
    string? SupplierName,
    Guid ItemId,
    string ItemCode,
    string ItemName,
    string? ItemArabicName,
    decimal OrderedQuantity,
    decimal ReceivedQuantity,
    decimal RemainingQuantity,
    decimal? RemainingValue,
    DateTimeOffset CreatedAt);

public sealed record OpenCommitmentsReportDto(
    IReadOnlyList<OpenCommitmentDto> Lines,
    decimal TotalRemainingValue,
    int OpenRequisitionCount,
    int OpenPurchaseOrderCount);

/// <summary>
/// What the hospital has committed to and not yet received (spec §38 "Open Commitments: open
/// requisitions/POs and remaining quantities").
///
/// Requisitions and purchase orders are reported together because the commitment is the same
/// question from a planner's point of view -- stock that is spoken for but has not arrived -- even
/// though only the order is a commercial commitment.
/// </summary>
public sealed record GetOpenCommitmentsQuery(Guid? SupplierId)
    : IQuery<Result<OpenCommitmentsReportDto>>, IRequirePermission
{
    public string PermissionCode => "inventory:reports:read";
}

public sealed class GetOpenCommitmentsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetOpenCommitmentsQuery, Result<OpenCommitmentsReportDto>>
{
    private static readonly PurchaseOrderStatus[] OpenOrderStatuses =
    [
        PurchaseOrderStatus.Approved, PurchaseOrderStatus.Sent, PurchaseOrderStatus.PartiallyReceived,
    ];

    public async Task<Result<OpenCommitmentsReportDto>> Handle(
        GetOpenCommitmentsQuery request, CancellationToken cancellationToken)
    {
        var orderQuery = dbContext.PurchaseOrders.AsNoTracking()
            .Where(o => OpenOrderStatuses.Contains(o.Status));

        if (request.SupplierId is { } supplierId)
            orderQuery = orderQuery.Where(o => o.SupplierId == supplierId);

        // Only the lines still open come back, already joined to their order, item and supplier --
        // rather than every line of every open order, filtered here, beside a copy of the whole
        // supplier table.
        var openLines = await dbContext.PurchaseOrderLines.AsNoTracking()
            .Where(l => l.OrderedQuantity > l.ReceivedQuantity)
            .Join(orderQuery, l => l.PurchaseOrderId, o => o.Id, (l, o) => new { Line = l, Order = o })
            .Select(x => new
            {
                x.Order.Id,
                x.Order.Number,
                x.Order.Status,
                x.Order.SupplierId,
                SupplierName = dbContext.Suppliers.Where(s => s.Id == x.Order.SupplierId).Select(s => s.Name).FirstOrDefault(),
                x.Line.ItemId,
                ItemCode = dbContext.Items.Where(i => i.Id == x.Line.ItemId).Select(i => i.Code).FirstOrDefault(),
                ItemName = dbContext.Items.Where(i => i.Id == x.Line.ItemId).Select(i => i.Name).FirstOrDefault(),
                ItemArabicName = dbContext.Items.Where(i => i.Id == x.Line.ItemId).Select(i => i.ArabicName).FirstOrDefault(),
                x.Line.OrderedQuantity,
                x.Line.ReceivedQuantity,
                x.Line.UnitCost,
                x.Order.CreatedAt,
            })
            .ToListAsync(cancellationToken);

        var lines = openLines
            .Select(l =>
            {
                var remaining = l.OrderedQuantity - l.ReceivedQuantity;

                return new OpenCommitmentDto(
                    "PurchaseOrder", l.Id, l.Number, l.Status.ToString(),
                    l.SupplierId, l.SupplierName,
                    l.ItemId, l.ItemCode ?? "-", l.ItemName ?? "-", l.ItemArabicName,
                    l.OrderedQuantity, l.ReceivedQuantity, remaining,
                    l.UnitCost is { } cost ? Math.Round(remaining * cost, 4) : null,
                    l.CreatedAt);
            })
            .ToList();

        // Requisitions are counted, not itemised: an approved requisition is a stated need rather
        // than a quantity anybody has committed to buy, so listing its lines beside real orders
        // would overstate what is genuinely on its way.
        var openRequisitionCount = await dbContext.PurchaseRequisitions.AsNoTracking()
            .CountAsync(
                r => r.Status == PurchaseRequisitionStatus.Submitted || r.Status == PurchaseRequisitionStatus.Approved,
                cancellationToken);

        var ordered = lines
            .OrderByDescending(l => l.RemainingValue ?? 0m)
            .ThenBy(l => l.Number)
            .ToList();

        return Result.Success(new OpenCommitmentsReportDto(
            ordered,
            ordered.Sum(l => l.RemainingValue ?? 0m),
            openRequisitionCount,
            ordered.Select(l => l.DocumentId).Distinct().Count()));
    }
}
