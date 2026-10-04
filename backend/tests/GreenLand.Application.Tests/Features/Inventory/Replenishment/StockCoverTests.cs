using GreenLand.Application.Features.Inventory.Dashboard.Queries.GetCoverHeatmap;
using GreenLand.Application.Features.Inventory.Replenishment.Queries.GetStockCover;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Inventory.Replenishment;

/// <summary>The cover arithmetic on its own (HIS-052): no database, no dates, just the rules.</summary>
public class StockCoverMathTests
{
    [Fact]
    public void NoConsumption_HasNoCoverFigure_AndIsNotShortOfAnything()
    {
        Assert.Null(StockCoverMath.CoverDays(15m, 0m));
        Assert.Equal(StockCoverStatus.Covered, StockCoverMath.Status(null, 7));
        Assert.Equal(StockCoverStatus.Covered, StockCoverMath.Status(null, null));
    }

    [Fact]
    public void Cover_IsOnHandOverDailyUse_ToOneDecimal()
    {
        Assert.Equal(15m, StockCoverMath.CoverDays(15m, 1m));
        Assert.Equal(7.5m, StockCoverMath.CoverDays(15m, 2m));
        Assert.Equal(0m, StockCoverMath.CoverDays(-3m, 1m));
    }

    [Theory]
    [InlineData(5.0, 7, StockCoverStatus.Short)]
    [InlineData(7.0, 7, StockCoverStatus.Tight)]
    [InlineData(13.9, 7, StockCoverStatus.Tight)]
    [InlineData(14.0, 7, StockCoverStatus.Covered)]
    [InlineData(5.0, null, StockCoverStatus.Unknown)]
    public void Status_ComparesCoverWithOneAndTwoLeadTimes(double coverDays, int? leadTime, StockCoverStatus expected) =>
        Assert.Equal(expected, StockCoverMath.Status((decimal)coverDays, leadTime));

    [Fact]
    public void Median_TakesTheMiddleValue_OrTheMeanOfTheTwoMiddleOnes()
    {
        Assert.Null(StockCoverMath.Median([]));
        Assert.Equal(9, StockCoverMath.Median([20, 5, 9]));
        Assert.Equal(7, StockCoverMath.Median([5, 9]));
        Assert.Equal(8, StockCoverMath.Median([5, 10]));
    }

    /// <summary>
    /// The heatmap cell (HIS-061) is the group's shelf over the group's rate, judged against the
    /// slowest supplier in the cell -- not an average of per-item figures, which would let one slow
    /// item hide a fast one that is about to run out.
    /// </summary>
    [Fact]
    public void HeatmapCell_IsTheGroupShelfOverTheGroupRate_JudgedAgainstTheLongestLeadTime()
    {
        var warehouse = Guid.NewGuid();
        var category = Guid.NewGuid();

        var cell = GetCoverHeatmapQueryHandler.Cell(warehouse, category,
        [
            // 100 on hand, 1/day, lead time 5: alone it would be Covered.
            new StockCoverDto(Guid.NewGuid(), warehouse, 100m, 1m, 100m, 5, StockCoverStatus.Covered),
            // 4 on hand, 4/day, lead time 12: alone it is Short.
            new StockCoverDto(Guid.NewGuid(), warehouse, 4m, 4m, 1m, 12, StockCoverStatus.Short),
        ]);

        Assert.Equal(104m, cell.OnHand);
        Assert.Equal(5m, cell.AverageDailyConsumption);
        Assert.Equal(20.8m, cell.CoverDays);
        Assert.Equal(2, cell.ItemCount);
        // 20.8 days against a 12-day lead time: more than one, less than two -> Tight.
        Assert.Equal(StockCoverStatus.Tight, cell.Status);

        var idle = GetCoverHeatmapQueryHandler.Cell(warehouse, category,
            [new StockCoverDto(Guid.NewGuid(), warehouse, 10m, 0m, null, null, StockCoverStatus.Covered)]);

        Assert.Null(idle.CoverDays);
        Assert.Equal(StockCoverStatus.Covered, idle.Status);
    }
}

/// <summary>
/// The reads behind the figure, on Postgres because the window and the order-to-receipt days are
/// date arithmetic the database does. Ledger: 15 on hand; 30 issued inside the 30-day window and 100
/// issued the day before it; a return of 5. Three receipts 5, 9 and 20 days after their orders.
/// </summary>
public class StockCoverQueryTests : IDisposable
{
    private readonly PostgresFixture _fixture = new();
    private readonly FakeDateTimeProvider _clock = new();

    private readonly Guid _itemId;
    private readonly Guid _warehouseId;

    public StockCoverQueryTests()
    {
        var db = _fixture.DbContext;
        var now = _clock.UtcNow;

        var category = ItemCategory.Create("CAT1", "Category 1");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var item = Item.Create("ITEM1", "Item One", category.Id, uom.Id);
        var warehouse = Warehouse.Create("WH1", "Warehouse One");
        var supplier = Supplier.Create("SUP1", "Supplier One");
        db.AddRange(category, uom, item, warehouse, supplier);
        db.SaveChanges();

        _itemId = item.Id;
        _warehouseId = warehouse.Id;

        db.StockBalances.Add(StockBalance.Create(item.Id, warehouse.Id, null, null, StockStatus.Available, 15m));

        var inWindow = InventoryTransaction.Create(InventoryTransactionType.Issue, item.Id, warehouse.Id, 30m);
        var beforeWindow = InventoryTransaction.Create(InventoryTransactionType.Issue, item.Id, warehouse.Id, 100m);
        var returned = InventoryTransaction.Create(InventoryTransactionType.ReturnIn, item.Id, warehouse.Id, 5m);
        var transferred = InventoryTransaction.Create(InventoryTransactionType.TransferOut, item.Id, warehouse.Id, 40m);
        db.InventoryTransactions.AddRange(inWindow, beforeWindow, returned, transferred);
        db.SaveChanges();

        // The audit interceptor stamps CreatedAt with "now" on insert; the back-dated one is moved
        // afterwards, the way the ledger's own CreatedAt would read for an issue posted 31 days ago.
        db.InventoryTransactions.Where(t => t.Id == beforeWindow.Id)
            .ExecuteUpdate(s => s.SetProperty(t => t.CreatedAt, now.AddDays(-31)));

        foreach (var days in new[] { 5, 9, 20 })
        {
            var sentAt = now.AddDays(-60 - days);
            var po = PurchaseOrder.Create($"PO-{days}", supplier.Id, warehouse.Id);
            po.AddLine(item.Id, 10m);
            po.Submit();
            po.Approve(Guid.NewGuid(), DateTimeOffset.UtcNow);
            po.Send(sentAt);
            db.PurchaseOrders.Add(po);
            db.SaveChanges();

            var receipt = GoodsReceipt.Create(id => $"GRN-{days}", po.Id, warehouse.Id, sentAt.AddDays(days));
            receipt.AddLine(po.Lines.First().Id, item.Id, 10m);
            db.GoodsReceipts.Add(receipt);
            db.SaveChanges();
        }

        db.ChangeTracker.Clear();
    }

    private GetStockCoverQueryHandler Handler() => new(_fixture.DbContext, _clock);

    [RequiresPostgresFact]
    public async Task Cover_CountsIssuesInTheWindowOnly_NotReturnsOrTransfers()
    {
        var result = await Handler().Handle(new GetStockCoverQuery(_warehouseId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var row = Assert.Single(result.Value);

        Assert.Equal(_itemId, row.ItemId);
        Assert.Equal(15m, row.OnHand);
        // 30 issued in 30 days; the 100 before the window, the 5 returned and the 40 transferred out do not count.
        Assert.Equal(1m, row.AverageDailyConsumption);
        Assert.Equal(15m, row.CoverDays);
    }

    [RequiresPostgresFact]
    public async Task LeadTime_IsTheMedianOrderToReceiptDays_AndDecidesTheStatus()
    {
        var result = await Handler().Handle(new GetStockCoverQuery(_warehouseId), CancellationToken.None);

        var row = Assert.Single(result.Value);

        // Receipts landed 5, 9 and 20 days after their orders were sent: the median is 9.
        Assert.Equal(9, row.SupplierLeadTimeDays);
        // 15 days of cover against a 9-day lead time: an order placed now lands, with less than one more lead time to spare.
        Assert.Equal(StockCoverStatus.Tight, row.Status);
    }

    [RequiresPostgresFact]
    public async Task AWiderWindow_DilutesTheRate_AndAnUnknownItemIsNotARow()
    {
        var wide = await Handler().Handle(new GetStockCoverQuery(_warehouseId, WindowDays: 60), CancellationToken.None);
        var row = Assert.Single(wide.Value);

        // 130 issued over 60 days.
        Assert.Equal(2.1667m, row.AverageDailyConsumption);
        Assert.Equal(6.9m, row.CoverDays);
        Assert.Equal(StockCoverStatus.Short, row.Status);

        var other = await Handler().Handle(new GetStockCoverQuery(_warehouseId, [Guid.NewGuid()]), CancellationToken.None);
        Assert.Empty(other.Value);
    }

    [RequiresPostgresFact]
    public async Task TheGateway_ReadsTheSameFigure()
    {
        var gateway = new GreenLand.Application.Features.Inventory.Common.InventoryStockGateway(
            _fixture.DbContext, _fixture.ConcurrencyLock, _clock, _fixture.DocumentNumberGenerator);

        var rows = await gateway.GetStockCoverAsync([_itemId], [_warehouseId], CancellationToken.None);

        var row = Assert.Single(rows);
        Assert.Equal(15m, row.CoverDays);
        Assert.Equal(9, row.SupplierLeadTimeDays);
    }

    /// <summary>The dashboard heatmap (HIS-061) is the same reader folded to warehouse × category.</summary>
    [RequiresPostgresFact]
    public async Task TheHeatmap_FoldsTheSameFigureByWarehouseAndCategory()
    {
        var result = await new GetCoverHeatmapQueryHandler(_fixture.DbContext, _clock)
            .Handle(new GetCoverHeatmapQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var warehouse = Assert.Single(result.Value.Warehouses);
        var category = Assert.Single(result.Value.Categories);
        Assert.Equal("WH1", warehouse.Code);
        Assert.Equal("CAT1", category.Code);

        var cell = Assert.Single(result.Value.Cells);
        Assert.Equal(warehouse.Id, cell.WarehouseId);
        Assert.Equal(category.Id, cell.CategoryId);
        Assert.Equal(15m, cell.OnHand);
        Assert.Equal(15m, cell.CoverDays);
        Assert.Equal(1, cell.ItemCount);
        Assert.Equal(StockCoverStatus.Tight, cell.Status);
    }

    public void Dispose() => _fixture.Dispose();
}
