using GreenLand.Application.Features.Inventory.Items.Queries.GetItem360;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Xunit.Abstractions;

namespace GreenLand.Application.Tests.Features.Inventory.Items;

/// <summary>
/// Item 360 (HIS-064): the item's facts read once as grouped sub-queries -- the balances a GROUP BY,
/// the lots a correlated SUM, the open documents a join -- the figures right on a small world, the
/// facility narrowing reaching through the warehouse, and a validator that only moves when the
/// facts do. The SQL is printed so a slide back to client evaluation is visible.
/// </summary>
public class Item360Tests(ITestOutputHelper output) : IDisposable
{
    private readonly PostgresFixture _fixture = new();
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 1, 8, 0, 0, TimeSpan.Zero));

    private GetItem360QueryHandler Handler() => new(_fixture.DbContext, _clock);

    [RequiresPostgresFact]
    public async Task Balances_Lots_AndOpenDocuments_AreGroupedInSql()
    {
        var world = await SeedAsync();

        var balances = Item360Reader.BalancesQuery(_fixture.DbContext, world.ItemId, [world.WarehouseA, world.WarehouseB]).ToQueryString();
        output.WriteLine(balances);
        Assert.Contains("GROUP BY", balances, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("SUM(", balances, StringComparison.OrdinalIgnoreCase);

        var lots = Item360Reader.LotsQuery(_fixture.DbContext, world.ItemId, [world.WarehouseA, world.WarehouseB]).ToQueryString();
        output.WriteLine(lots);
        Assert.Contains("SUM(", lots, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("COUNT(", lots, StringComparison.OrdinalIgnoreCase);

        var open = Item360Reader.OpenPurchaseOrderLinesQuery(_fixture.DbContext, world.ItemId, [world.WarehouseA, world.WarehouseB]).ToQueryString();
        output.WriteLine(open);
        Assert.Contains("\"OrderedQuantity\" > ", open);
        Assert.Contains("JOIN", open, StringComparison.OrdinalIgnoreCase);
    }

    [RequiresPostgresFact]
    public async Task The360_FoldsEveryPartOfTheItem_WithTheRightFigures()
    {
        var world = await SeedAsync();

        var result = await Handler().Handle(new GetItem360Query(world.ItemId), CancellationToken.None);

        Assert.True(result.IsSuccess, result.FirstError.Message);
        var dto = result.Value;

        Assert.Equal("ITEM-1", dto.Item.Code);
        Assert.Equal(70m, dto.Summary.TotalOnHand); // 50 available A + 15 available B + 5 quarantine A
        Assert.Equal(65m, dto.Summary.AvailableOnHand);
        Assert.Equal(5m, dto.Summary.QuarantinedOnHand);
        Assert.Equal(2, dto.Summary.WarehouseCount);
        Assert.Equal(3, dto.Balances.Count);

        Assert.Equal(2, dto.Lots.Count);
        var soon = dto.Lots.Single(l => l.LotNumber == "LOT-SOON");
        Assert.Equal(50m, soon.QuantityOnHand);
        Assert.Equal(20, soon.DaysUntilExpiry);
        Assert.Equal(1, soon.WarehouseCount);
        Assert.True(dto.Lots.Single(l => l.LotNumber == "LOT-LATE").IsRecallBlocked);
        Assert.Equal(1, dto.Summary.ExpiringSoonLotCount);

        Assert.Equal(["ISSUE-1", "GRN-1"], dto.Movements.Select(m => m.ReferenceNumber)); // newest first
        Assert.False(dto.Movements[0].IsInbound);

        var supplier = Assert.Single(dto.Suppliers);
        Assert.Equal("SUP-1", supplier.SupplierCode);
        Assert.Equal(4.5m, supplier.LastPrice);
        Assert.Equal(7m, supplier.LastReceiptUnitCost);

        var coverA = dto.Cover.Single(c => c.WarehouseId == world.WarehouseA);
        Assert.Equal(50m, coverA.OnHand);
        Assert.Equal(20m, coverA.ReorderPoint);
        Assert.Equal(100m, coverA.ParQuantity);

        var openOrder = Assert.Single(dto.OpenDocuments);
        Assert.Equal("purchase-order", openOrder.Kind);
        Assert.Equal(30m, openOrder.Outstanding); // 40 ordered, 10 received
        Assert.Equal($"/inventory/purchase-orders/{world.OpenOrderId}", openOrder.Route);

        var recall = Assert.Single(dto.Recalls);
        Assert.Equal(ProductRecallStatus.Active, recall.Status);
        Assert.Equal(1, dto.Summary.OpenRecallCount);

        Assert.StartsWith("W/\"", dto.ETag);
    }

    [RequiresPostgresFact]
    public async Task The360_NarrowedToAFacility_ShowsThatSitesStockAndDocumentsOnly_ButEveryRecall()
    {
        var world = await SeedAsync();

        var dto = (await Handler().Handle(new GetItem360Query(world.ItemId) { FacilityId = world.FacilityB }, CancellationToken.None)).Value;

        Assert.Equal(15m, dto.Summary.TotalOnHand);
        Assert.Single(dto.Balances);
        Assert.Empty(dto.OpenDocuments); // the open order is at warehouse A
        Assert.Equal(0m, dto.Lots.Single(l => l.LotNumber == "LOT-SOON").QuantityOnHand); // the lot exists, its stock is elsewhere
        Assert.Single(dto.Recalls);
        Assert.Empty(dto.Movements);
    }

    [RequiresPostgresFact]
    public async Task TheETag_IsStableUntilAFactChanges()
    {
        var world = await SeedAsync();

        var first = (await Handler().Handle(new GetItem360Query(world.ItemId), CancellationToken.None)).Value.ETag;
        var again = (await Handler().Handle(new GetItem360Query(world.ItemId), CancellationToken.None)).Value.ETag;
        Assert.Equal(first, again);

        _fixture.DbContext.InventoryTransactions.Add(InventoryTransaction.Create(
            InventoryTransactionType.Issue, world.ItemId, world.WarehouseA, 1m, referenceNumber: "ISSUE-2"));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var moved = (await Handler().Handle(new GetItem360Query(world.ItemId), CancellationToken.None)).Value.ETag;
        Assert.NotEqual(first, moved);
    }

    [RequiresPostgresFact]
    public async Task AnUnknownItem_IsNotFound()
    {
        var result = await Handler().Handle(new GetItem360Query(Guid.NewGuid()), CancellationToken.None);
        Assert.Equal("Item.NotFound", result.FirstError.Code);
    }

    // ---- Seeding --------------------------------------------------------------------------------

    private sealed record World(Guid ItemId, Guid WarehouseA, Guid WarehouseB, Guid FacilityB, Guid OpenOrderId);

    private async Task<World> SeedAsync()
    {
        var facilityA = Guid.NewGuid();
        var facilityB = Guid.NewGuid();
        var category = ItemCategory.Create("CAT1", "Category 1");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var warehouseA = Warehouse.Create("WH-A", "Warehouse A", facilityId: facilityA);
        var warehouseB = Warehouse.Create("WH-B", "Warehouse B", facilityId: facilityB);
        var supplier = Supplier.Create("SUP-1", "Acme Medical");
        _fixture.DbContext.AddRange(category, uom, warehouseA, warehouseB, supplier);
        await _fixture.DbContext.SaveChangesAsync();

        var item = Item.Create("ITEM-1", "Acme gloves", category.Id, uom.Id, minQuantity: 10m);
        _fixture.DbContext.Items.Add(item);
        await _fixture.DbContext.SaveChangesAsync();

        var soon = StockLot.Create(item.Id, "LOT-SOON", new DateOnly(2026, 6, 21));
        var late = StockLot.Create(item.Id, "LOT-LATE", new DateOnly(2027, 12, 31));
        late.BlockForRecall();
        _fixture.DbContext.StockLots.AddRange(soon, late);
        await _fixture.DbContext.SaveChangesAsync();

        _fixture.DbContext.StockBalances.AddRange(
            StockBalance.Create(item.Id, warehouseA.Id, null, soon.Id, StockStatus.Available, 50m),
            StockBalance.Create(item.Id, warehouseA.Id, null, late.Id, StockStatus.Quarantine, 5m),
            StockBalance.Create(item.Id, warehouseB.Id, null, null, StockStatus.Available, 15m));

        _fixture.DbContext.SupplierItems.Add(SupplierItem.Create(
            supplier.Id, item.Id, leadTimeDays: 7, lastPrice: 4.5m, currency: "SAR", lastPriceEffectiveDate: new DateOnly(2026, 5, 1), isPreferred: true));
        _fixture.DbContext.StockParLevels.Add(StockParLevel.Create(item.Id, warehouseA.Id, reorderPoint: 20m, parQuantity: 100m));

        // A received order (the last receipt cost) and an open one (30 still to arrive).
        var received = PurchaseOrder.Create("PO-RECEIVED", supplier.Id, warehouseA.Id);
        received.AddLine(item.Id, 10m, unitCost: 7m);
        received.Submit();
        received.Approve(Guid.NewGuid(), DateTimeOffset.UtcNow);
        var open = PurchaseOrder.Create("PO-OPEN", supplier.Id, warehouseA.Id);
        open.AddLine(item.Id, 40m, unitCost: 7m);
        open.Submit();
        open.Approve(Guid.NewGuid(), DateTimeOffset.UtcNow);
        _fixture.DbContext.PurchaseOrders.AddRange(received, open);
        await _fixture.DbContext.SaveChangesAsync();

        open.RecordReceipt(open.Lines.First().Id, 10m);
        received.RecordReceipt(received.Lines.First().Id, 10m); // fully received: not an open document
        var receipt = GoodsReceipt.Create(_ => "GRN-1", received.Id, warehouseA.Id, _clock.UtcNow.AddDays(-2));
        receipt.AddLine(received.Lines.First().Id, item.Id, 10m, unitCost: 7m);
        _fixture.DbContext.GoodsReceipts.Add(receipt);

        // Two postings an hour apart: the audit clock in the fixture is fixed, so the times are pinned by hand.
        var receiptTx = InventoryTransaction.Create(InventoryTransactionType.Receipt, item.Id, warehouseA.Id, 10m, referenceNumber: "GRN-1");
        var issueTx = InventoryTransaction.Create(InventoryTransactionType.Issue, item.Id, warehouseA.Id, 3m, referenceNumber: "ISSUE-1");
        _fixture.DbContext.InventoryTransactions.AddRange(receiptTx, issueTx);
        await _fixture.DbContext.SaveChangesAsync();
        receiptTx.CreatedAt = _clock.UtcNow.AddHours(-2);
        issueTx.CreatedAt = _clock.UtcNow.AddHours(-1);

        var recall = ProductRecall.Create(_ => "REC-1", item.Id, RecallSource.Supplier, RecallClassification.ClassII, "Contamination", _clock.UtcNow);
        _fixture.DbContext.ProductRecalls.Add(recall);
        await _fixture.DbContext.SaveChangesAsync();
        recall.Activate(Guid.NewGuid(), _clock.UtcNow);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        return new World(item.Id, warehouseA.Id, warehouseB.Id, facilityB, open.Id);
    }

    public void Dispose() => _fixture.Dispose();
}
