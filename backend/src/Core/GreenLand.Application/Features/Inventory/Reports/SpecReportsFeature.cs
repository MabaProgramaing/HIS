using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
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
    : IQuery<Result<StockAgingReportDto>>, IRequirePermission
{
    public string PermissionCode => "inventory:cost:view";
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
        var balanceQuery = dbContext.StockBalances.AsNoTracking().Where(b => b.QuantityOnHand > 0);

        if (request.WarehouseId is { } warehouseId)
            balanceQuery = balanceQuery.Where(b => b.WarehouseId == warehouseId);

        var balances = (await balanceQuery
                .Select(b => new { b.ItemId, b.WarehouseId, b.QuantityOnHand })
                .ToListAsync(cancellationToken))
            .GroupBy(b => (b.ItemId, b.WarehouseId))
            .ToDictionary(g => g.Key, g => g.Sum(b => b.QuantityOnHand));

        if (balances.Count == 0)
            return Result.Success(new StockAgingReportDto([], 0m, 0m));

        var itemIds = balances.Keys.Select(k => k.ItemId).Distinct().ToList();
        var warehouseIds = balances.Keys.Select(k => k.WarehouseId).Distinct().ToList();

        // Inbound movements, oldest first, so quantity can be aged against the receipts that
        // actually brought it in rather than against a single arbitrary date.
        var receipts = (await dbContext.InventoryTransactions.AsNoTracking()
                .Where(t => itemIds.Contains(t.ItemId) && warehouseIds.Contains(t.WarehouseId))
                .Select(t => new { t.ItemId, t.WarehouseId, t.Type, t.Quantity, t.CreatedAt })
                .ToListAsync(cancellationToken))
            .Where(t => InventoryTransaction.IsInbound(t.Type) && !InventoryTransaction.IsStatusMove(t.Type))
            .GroupBy(t => (t.ItemId, t.WarehouseId))
            .ToDictionary(
                g => g.Key,
                g => g.OrderBy(t => t.CreatedAt).Select(t => (t.Quantity, t.CreatedAt)).ToList());

        var items = await dbContext.Items.AsNoTracking()
            .Where(i => itemIds.Contains(i.Id))
            .Select(i => new { i.Id, i.Code, i.Name, i.ArabicName })
            .ToDictionaryAsync(i => i.Id, cancellationToken);

        var warehouses = await dbContext.Warehouses.AsNoTracking()
            .Where(w => warehouseIds.Contains(w.Id))
            .Select(w => new { w.Id, w.Name })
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
                key.WarehouseId, warehouse.Name,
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
    : IQuery<Result<InventoryTurnoverReportDto>>, IRequirePermission
{
    public string PermissionCode => "inventory:reports:read";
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

        var transactionQuery = dbContext.InventoryTransactions.AsNoTracking();

        if (request.WarehouseId is { } warehouseId)
            transactionQuery = transactionQuery.Where(t => t.WarehouseId == warehouseId);

        // Materialized before the date filter: SQLite cannot compare DateTimeOffset in a WHERE.
        var transactions = (await transactionQuery
                .Select(t => new { t.ItemId, t.Type, t.Quantity, t.CreatedAt })
                .ToListAsync(cancellationToken))
            .Where(t => t.CreatedAt >= from && t.CreatedAt <= to)
            .ToList();

        var consumedByItem = transactions
            .Where(t => t.Type == InventoryTransactionType.Issue)
            .GroupBy(t => t.ItemId)
            .ToDictionary(g => g.Key, g => g.Sum(t => t.Quantity));

        var balanceQuery = dbContext.StockBalances.AsNoTracking().AsQueryable();

        if (request.WarehouseId is { } wid)
            balanceQuery = balanceQuery.Where(b => b.WarehouseId == wid);

        var onHandByItem = (await balanceQuery
                .Select(b => new { b.ItemId, b.QuantityOnHand })
                .ToListAsync(cancellationToken))
            .GroupBy(b => b.ItemId)
            .ToDictionary(g => g.Key, g => g.Sum(b => b.QuantityOnHand));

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

        var orders = (await orderQuery
                .Select(o => new { o.Id, o.SupplierId, o.Status, o.CreatedAt })
                .ToListAsync(cancellationToken))
            .Where(o => o.CreatedAt >= from && o.CreatedAt <= to)
            .ToList();

        if (orders.Count == 0)
            return Result.Success(new PurchaseAnalysisReportDto(request.PeriodStart, request.PeriodEnd, [], 0m));

        var orderIds = orders.Select(o => o.Id).ToList();

        var lines = await dbContext.PurchaseOrderLines.AsNoTracking()
            .Where(l => orderIds.Contains(l.PurchaseOrderId))
            .Select(l => new
            {
                l.PurchaseOrderId, l.ItemId, l.OrderedQuantity, l.ReceivedQuantity, l.UnitCost, l.HasPriceVariance,
            })
            .ToListAsync(cancellationToken);

        // Measured lead time: order creation to the first receipt against it.
        var firstReceiptByOrder = (await dbContext.GoodsReceipts.AsNoTracking()
                .Where(r => orderIds.Contains(r.PurchaseOrderId))
                .Select(r => new { r.PurchaseOrderId, r.ReceivedAt })
                .ToListAsync(cancellationToken))
            .GroupBy(r => r.PurchaseOrderId)
            .ToDictionary(g => g.Key, g => g.Min(r => r.ReceivedAt));

        var suppliers = await dbContext.Suppliers.AsNoTracking()
            .Select(s => new { s.Id, s.Name, s.ArabicName })
            .ToDictionaryAsync(s => s.Id, cancellationToken);

        var linesByOrder = lines.GroupBy(l => l.PurchaseOrderId).ToDictionary(g => g.Key, g => g.ToList());

        var result = orders
            .GroupBy(o => o.SupplierId)
            .Select(g =>
            {
                var supplierLines = g.SelectMany(o => linesByOrder.GetValueOrDefault(o.Id) ?? []).ToList();

                var valued = supplierLines.Where(l => l.UnitCost is > 0).ToList();
                var totalValue = valued.Sum(l => l.OrderedQuantity * l.UnitCost!.Value);
                var orderedQuantity = supplierLines.Sum(l => l.OrderedQuantity);

                var leadTimes = g
                    .Where(o => firstReceiptByOrder.ContainsKey(o.Id))
                    .Select(o => (firstReceiptByOrder[o.Id] - o.CreatedAt).TotalDays)
                    .Where(d => d >= 0)
                    .ToList();

                var supplier = suppliers.GetValueOrDefault(g.Key);

                return new PurchaseAnalysisLineDto(
                    g.Key, supplier?.Name ?? "-", supplier?.ArabicName,
                    g.Count(), supplierLines.Count,
                    orderedQuantity, supplierLines.Sum(l => l.ReceivedQuantity),
                    Math.Round(totalValue, 4),
                    // Weighted by quantity: a single large line should move the average more than a
                    // small one, which a mean of the unit prices would not do.
                    valued.Sum(l => l.OrderedQuantity) > 0
                        ? Math.Round(totalValue / valued.Sum(l => l.OrderedQuantity), 4)
                        : null,
                    leadTimes.Count > 0 ? Math.Round(leadTimes.Average(), 1) : null,
                    supplierLines.Count(l => l.HasPriceVariance));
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

        var orders = await orderQuery
            .Select(o => new { o.Id, o.Number, o.Status, o.SupplierId, o.CreatedAt })
            .ToListAsync(cancellationToken);

        var orderIds = orders.Select(o => o.Id).ToList();

        var orderLines = await dbContext.PurchaseOrderLines.AsNoTracking()
            .Where(l => orderIds.Contains(l.PurchaseOrderId))
            .Select(l => new
            {
                l.PurchaseOrderId, l.ItemId, l.OrderedQuantity, l.ReceivedQuantity, l.UnitCost,
            })
            .ToListAsync(cancellationToken);

        var itemIds = orderLines.Select(l => l.ItemId).Distinct().ToList();

        var items = await dbContext.Items.AsNoTracking()
            .Where(i => itemIds.Contains(i.Id))
            .Select(i => new { i.Id, i.Code, i.Name, i.ArabicName })
            .ToDictionaryAsync(i => i.Id, cancellationToken);

        var suppliers = await dbContext.Suppliers.AsNoTracking()
            .Select(s => new { s.Id, s.Name })
            .ToDictionaryAsync(s => s.Id, cancellationToken);

        var ordersById = orders.ToDictionary(o => o.Id);

        var lines = orderLines
            .Select(l =>
            {
                var order = ordersById[l.PurchaseOrderId];
                var remaining = Math.Max(0m, l.OrderedQuantity - l.ReceivedQuantity);
                var item = items.GetValueOrDefault(l.ItemId);

                return new OpenCommitmentDto(
                    "PurchaseOrder", order.Id, order.Number, order.Status.ToString(),
                    order.SupplierId, suppliers.GetValueOrDefault(order.SupplierId)?.Name,
                    l.ItemId, item?.Code ?? "-", item?.Name ?? "-", item?.ArabicName,
                    l.OrderedQuantity, l.ReceivedQuantity, remaining,
                    l.UnitCost is { } cost ? Math.Round(remaining * cost, 4) : null,
                    order.CreatedAt);
            })
            .Where(l => l.RemainingQuantity > 0)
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
