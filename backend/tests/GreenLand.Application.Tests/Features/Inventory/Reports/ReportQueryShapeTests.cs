using GreenLand.Application.Features.Inventory.Reports.Queries.GetExpiringStock;
using GreenLand.Application.Features.Inventory.Reports.Queries.GetItemMovementAnalysis;
using GreenLand.Application.Features.Inventory.Reports.Queries.GetStockValuation;
using GreenLand.Application.Features.Inventory.Replenishment.Queries.GetStockCover;
using GreenLand.Application.Features.Inventory.Reports.Queries.GetWarehouseShortages;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Xunit.Abstractions;

namespace GreenLand.Application.Tests.Features.Inventory.Reports;

/// <summary>
/// The report handlers no longer pull a table into memory to sum, bucket or pick from it: each
/// asks the database for grouped conditional sums, a MAX per group, a month bucket, or the latest
/// row per item through a correlated subquery. Against real Postgres, because that is the provider
/// the translation has to hold for, and each test prints the SQL so a slide back to client
/// evaluation is visible in the output, not only in timing -- the same discipline as
/// <c>BalanceQueryShapeTests</c>. The numbers are checked too, on a small ledger.
/// </summary>
public class ReportQueryShapeTests : IDisposable
{
    private readonly ITestOutputHelper _output;
    private readonly PostgresFixture _fixture = new();

    private readonly Guid _itemId;
    private readonly Guid _warehouseId;
    private readonly Guid _supplierId;

    public ReportQueryShapeTests(ITestOutputHelper output)
    {
        _output = output;

        var category = ItemCategory.Create("CAT1", "Category 1");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var item = Item.Create("ITEM1", "Item One", category.Id, uom.Id, minQuantity: 100m);
        var warehouse = Warehouse.Create("WH1", "Warehouse One");
        var supplier = Supplier.Create("SUP1", "Supplier One");

        _fixture.DbContext.AddRange(category, uom, item, warehouse, supplier);
        _fixture.DbContext.SaveChanges();

        // Two priced receipts: 4.00 then 7.00. The later one is "the latest cost".
        foreach (var cost in new[] { 4m, 7m })
        {
            var po = PurchaseOrder.Create($"PO-{cost:0}", supplier.Id, warehouse.Id);
            po.AddLine(item.Id, 10m);
            po.Submit();
            po.Approve();
            _fixture.DbContext.PurchaseOrders.Add(po);
            _fixture.DbContext.SaveChanges();

            var receipt = GoodsReceipt.Create(id => $"GRN-{id.ToString()[^8..]}", po.Id, warehouse.Id, DateTimeOffset.UtcNow);
            receipt.AddLine(po.Lines.First().Id, item.Id, 10m, unitCost: cost);
            _fixture.DbContext.GoodsReceipts.Add(receipt);
            _fixture.DbContext.SaveChanges();
        }

        // Ledger: 20 received in a lot expiring soon, 5 issued.
        _fixture.DbContext.InventoryTransactions.AddRange(
            InventoryTransaction.Create(InventoryTransactionType.Receipt, item.Id, warehouse.Id, 20m,
                lotNumber: "LOT-1", expiryDate: DateOnly.FromDateTime(DateTime.UtcNow).AddDays(10), stockStatus: StockStatus.Available),
            InventoryTransaction.Create(InventoryTransactionType.Issue, item.Id, warehouse.Id, 5m, stockStatus: StockStatus.Available));
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _itemId = item.Id;
        _warehouseId = warehouse.Id;
        _supplierId = supplier.Id;
    }

    [RequiresPostgresFact]
    public async Task ExpiringStock_GroupsTheLotReceiptsAndTheScopeBalance_InSql()
    {
        var cutoff = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(90);
        var sql = _fixture.DbContext.InventoryTransactions.AsNoTracking()
            .Where(t => t.ExpiryDate != null && t.ExpiryDate <= cutoff && InventoryTransaction.InboundTypes.Contains(t.Type))
            .GroupBy(t => new { t.ItemId, t.WarehouseId, t.LotNumber, ExpiryDate = t.ExpiryDate!.Value })
            .Select(g => new { g.Key.LotNumber, Received = g.Sum(t => t.Quantity) })
            .ToQueryString();
        _output.WriteLine(sql);

        Assert.Contains("GROUP BY", sql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("SUM(", sql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("IsInbound", sql);

        var result = await new GetExpiringStockQueryHandler(_fixture.DbContext)
            .Handle(new GetExpiringStockQuery(_warehouseId, null, 90), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var line = Assert.Single(result.Value.Lines);
        Assert.Equal("LOT-1", line.LotNumber);
        // 20 received, capped by the scope balance 20 - 5 = 15.
        Assert.Equal(15m, line.QuantityOnHand);
    }

    [RequiresPostgresFact]
    public async Task Shortages_FoldTheBalancesAndTheSupplierHistory_InSql()
    {
        var itemIds = new List<Guid> { _itemId };
        var sql = _fixture.DbContext.PurchaseOrderLines.AsNoTracking()
            .Where(l => itemIds.Contains(l.ItemId))
            .Join(_fixture.DbContext.PurchaseOrders.AsNoTracking(), l => l.PurchaseOrderId, p => p.Id,
                (l, p) => new { l.ItemId, p.SupplierId, p.CreatedAt, l.OrderedQuantity })
            .GroupBy(h => new { h.ItemId, h.SupplierId })
            .Select(g => new { g.Key.SupplierId, Last = g.Max(h => h.CreatedAt), Orders = g.Count(), Quantity = g.Sum(h => h.OrderedQuantity) })
            .ToQueryString();
        _output.WriteLine(sql);

        Assert.Contains("GROUP BY", sql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("max(", sql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("count(", sql, StringComparison.OrdinalIgnoreCase);

        var result = await new GetWarehouseShortagesQueryHandler(_fixture.DbContext)
            .Handle(new GetWarehouseShortagesQuery(_warehouseId, null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var line = Assert.Single(result.Value.Lines);
        Assert.Equal(15m, line.QuantityOnHand);
        var suggestion = Assert.Single(line.SuggestedSuppliers);
        Assert.Equal(_supplierId, suggestion.SupplierId);
        Assert.Equal(2, suggestion.OrderCount);
        Assert.Equal(20m, suggestion.TotalQuantityOrdered);
    }

    [RequiresPostgresFact]
    public async Task LatestCostPerItem_IsOneCorrelatedSubquery_NotEveryPricedLine()
    {
        var itemIds = new List<Guid> { _itemId };
        var pricedLines = _fixture.DbContext.GoodsReceiptLines.AsNoTracking().Where(l => l.UnitCost != null);
        var query = pricedLines
            .Where(l => itemIds.Contains(l.ItemId))
            .Where(l => l.Id == pricedLines.Where(x => x.ItemId == l.ItemId).OrderByDescending(x => x.Id).Select(x => x.Id).First())
            .Select(l => new { l.ItemId, UnitCost = l.UnitCost!.Value });
        var sql = query.ToQueryString();
        _output.WriteLine(sql);

        Assert.Contains("ORDER BY", sql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("LIMIT 1", sql, StringComparison.OrdinalIgnoreCase);

        var latest = Assert.Single(await query.ToListAsync());
        Assert.Equal(7m, latest.UnitCost);

        var valuation = await new GetStockValuationQueryHandler(_fixture.DbContext)
            .Handle(new GetStockValuationQuery(_warehouseId, null), CancellationToken.None);

        Assert.True(valuation.IsSuccess);
        var line = Assert.Single(valuation.Value.Lines);
        Assert.Equal(15m, line.QuantityOnHand);
    }

    [RequiresPostgresFact]
    public async Task MovementAnalysis_BucketsByMonth_InSql()
    {
        var itemId = _itemId;
        var since = DateTimeOffset.UtcNow.AddMonths(-3);
        var sql = _fixture.DbContext.InventoryTransactions.AsNoTracking()
            .Where(t => t.ItemId == itemId && t.CreatedAt >= since)
            .GroupBy(t => new { t.CreatedAt.Year, t.CreatedAt.Month })
            .Select(g => new { g.Key.Year, g.Key.Month, Issued = g.Sum(t => t.Type == InventoryTransactionType.Issue ? t.Quantity : 0m) })
            .ToQueryString();
        _output.WriteLine(sql);

        Assert.Contains("GROUP BY", sql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("date_part", sql, StringComparison.OrdinalIgnoreCase);

        var result = await new GetItemMovementAnalysisQueryHandler(_fixture.DbContext)
            .Handle(new GetItemMovementAnalysisQuery(_itemId, 3), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(15m, result.Value.CurrentStockOnHand);
        Assert.Equal(5m, result.Value.TotalIssuedInPeriod);
        Assert.Equal(3, result.Value.MonthlyBreakdown.Count);
        Assert.Equal(15m, result.Value.MonthlyBreakdown[^1].EndOfMonthBalance);
        var warehouse = Assert.Single(result.Value.WarehouseBreakdown);
        Assert.Equal(15m, warehouse.QuantityOnHand);
        Assert.Equal(20m, warehouse.PeriodReceived);
    }
    [RequiresPostgresFact]
    public void SupplierScorecardDeliveries_AreOneGroupedQuery_WithTheDateArithmeticInSql()
    {
        // HIS-043: the on-time / late / delay fold. Each receipt's UTC calendar day is compared with
        // the latest due date of its order, and the lateness is a date difference -- in SQL, per
        // supplier, one row each. This used to load every receipt, line, schedule and inspection of
        // the period and fold them here.
        var db = _fixture.DbContext;
        var supplierIds = new List<Guid> { _supplierId };
        var ordersInPeriod = db.PurchaseOrders.AsNoTracking().Where(p => supplierIds.Contains(p.SupplierId));

        var sql = db.GoodsReceipts.AsNoTracking()
            .Where(r => r.Status != GoodsReceiptStatus.Voided)
            .Join(ordersInPeriod, r => r.PurchaseOrderId, p => p.Id, (r, p) => new { Receipt = r, p.SupplierId })
            .Select(x => new
            {
                x.SupplierId,
                ReceivedOn = DateOnly.FromDateTime(x.Receipt.ReceivedAt.UtcDateTime),
                Due = db.PurchaseOrderDeliverySchedules
                    .Where(s => db.PurchaseOrderLines.Where(l => l.PurchaseOrderId == x.Receipt.PurchaseOrderId).Select(l => l.Id).Contains(s.PurchaseOrderLineId))
                    .Max(s => (DateOnly?)(s.ConfirmedDate ?? s.RequestedDate)),
            })
            .GroupBy(x => x.SupplierId)
            .Select(g => new
            {
                SupplierId = g.Key,
                OnTime = g.Count(x => x.Due != null && x.ReceivedOn <= x.Due),
                Late = g.Count(x => x.Due != null && x.ReceivedOn > x.Due),
                DelayDays = g.Sum(x => x.Due != null && x.ReceivedOn > x.Due ? x.ReceivedOn.DayNumber - x.Due.Value.DayNumber : 0),
            })
            .ToQueryString();
        _output.WriteLine(sql);

        Assert.Single(System.Text.RegularExpressions.Regex.Matches(sql, "GROUP BY"));
        Assert.Contains("AT TIME ZONE 'UTC' AS date", sql);
        Assert.Contains("max(COALESCE(", sql);
        Assert.Contains("FILTER (WHERE", sql);
    }

    [RequiresPostgresFact]
    public async Task StockCover_SumsTheWindowedIssuesPerItemAndWarehouse_InOneGroupedQuery()
    {
        var since = DateTimeOffset.UtcNow.AddDays(-30);
        var sql = StockCoverReader.ConsumptionQuery(_fixture.DbContext, [_warehouseId], null, since).ToQueryString();
        _output.WriteLine(sql);

        Assert.Contains("GROUP BY", sql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("SUM(", sql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("\"Type\" = 'Issue'", sql);
        Assert.Contains("\"CreatedAt\" >= ", sql);

        // The lead-time sample does its date arithmetic in the database too: a day count, not two timestamps.
        var leadTimeSql = StockCoverReader.LeadTimeQuery(_fixture.DbContext, [_itemId], since).ToQueryString();
        _output.WriteLine(leadTimeSql);
        Assert.Contains("AT TIME ZONE 'UTC' AS date", leadTimeSql);
        Assert.Contains(" - ", leadTimeSql);

        var result = await new GetStockCoverQueryHandler(_fixture.DbContext, new FakeDateTimeProvider())
            .Handle(new GetStockCoverQuery(_warehouseId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var row = Assert.Single(result.Value);
        // This fixture keeps a ledger but no balance projection, so on-hand reads as nothing.
        Assert.Equal(0m, row.OnHand);
        // 5 issued in the window over 30 days.
        Assert.Equal(0.1667m, row.AverageDailyConsumption);
        Assert.Equal(0m, row.CoverDays);
    }

    // Without this the five databases this class clones were never dropped (HIS-047 found them in
    // the leftovers of every run).
    public void Dispose() => _fixture.Dispose();
}
