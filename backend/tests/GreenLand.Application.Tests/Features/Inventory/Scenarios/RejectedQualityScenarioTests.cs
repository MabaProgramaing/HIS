using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Inventory.Scenarios;

/// <summary>
/// Spec §43, "Rejected Quality": receive a batch, quarantine it, reject part or all, confirm it
/// **never enters Available**, then return it to the supplier or dispose of it.
///
/// The claim worth pinning is the middle one. Quarantine and rejection are easy to implement as
/// paperwork — a status field that says "rejected" while the quantity sits in the same pool
/// everybody issues from. What makes it a quality process rather than a formality is that rejected
/// stock is genuinely unavailable, and that is what this asserts at every step.
/// </summary>
public class RejectedQualityScenarioTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _warehouseId;
    private readonly Guid _supplierId;
    private readonly Guid _itemId;
    private readonly Guid _lotId;

    public RejectedQualityScenarioTests()
    {
        var category = ItemCategory.Create("CONS", "Consumables");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var warehouse = Warehouse.Create("MAIN", "Main Store");
        var supplier = Supplier.Create("SUP1", "Supplier One");

        _fixture.DbContext.ItemCategories.Add(category);
        _fixture.DbContext.UnitsOfMeasure.Add(uom);
        _fixture.DbContext.Warehouses.Add(warehouse);
        _fixture.DbContext.Suppliers.Add(supplier);
        _fixture.DbContext.SaveChanges();

        var item = Item.Create("ITM-GLOVE", "Examination Gloves", category.Id, uom.Id);
        _fixture.DbContext.Items.Add(item);
        _fixture.DbContext.SaveChanges();

        var lot = StockLot.Create(item.Id, "LOT-SUSPECT", DateOnly.FromDateTime(DateTime.UtcNow).AddYears(1));
        _fixture.DbContext.StockLots.Add(lot);
        _fixture.DbContext.SaveChanges();

        _warehouseId = warehouse.Id;
        _supplierId = supplier.Id;
        _itemId = item.Id;
        _lotId = lot.Id;
    }

    private async Task PostAsync(InventoryTransactionType type, decimal quantity, StockStatus status)
    {
        var tx = InventoryTransaction.Create(
            type, _itemId, _warehouseId, quantity, stockLotId: _lotId, stockStatus: status);

        _fixture.DbContext.InventoryTransactions.Add(tx);
        await StockBalanceProjector.ApplyAsync(_fixture.DbContext, tx, CancellationToken.None);
        await _fixture.DbContext.SaveChangesAsync(CancellationToken.None);
    }

    private async Task<decimal> BalanceAsync(StockStatus status)
    {
        var rows = await _fixture.DbContext.StockBalances
            .Where(b => b.ItemId == _itemId && b.WarehouseId == _warehouseId && b.StockStatus == status)
            .ToListAsync(CancellationToken.None);

        return rows.Sum(b => b.QuantityOnHand);
    }

    [Fact]
    public async Task RejectedStock_NeverEntersAvailableAndLeavesOnASupplierReturn()
    {
        // ---- 1. A batch of 500 arrives and goes straight to pending inspection ----------------------
        await PostAsync(InventoryTransactionType.Receipt, 500m, StockStatus.PendingInspection);

        // Arriving stock is not issuable stock. If this were Available, everything after it would be
        // theatre.
        Assert.Equal(500m, await BalanceAsync(StockStatus.PendingInspection));
        Assert.Equal(0m, await BalanceAsync(StockStatus.Available));

        // ---- 2. Inspection quarantines the whole batch ------------------------------------------------
        // Two paired legs, matching QuarantineFeature: the first leaves the status the stock was in,
        // the second brings it into the one it is moving to.
        await PostAsync(InventoryTransactionType.StatusChangeOut, 500m, StockStatus.PendingInspection);
        await PostAsync(InventoryTransactionType.StatusChangeIn, 500m, StockStatus.Quarantine);

        Assert.Equal(500m, await BalanceAsync(StockStatus.Quarantine));
        Assert.Equal(0m, await BalanceAsync(StockStatus.Available));

        // ---- 3. 200 pass, 300 are rejected --------------------------------------------------------------
        // Release is the real pair QuarantineFeature posts: QuarantineIn leaves the held status,
        // QuarantineRelease arrives in Available.
        await PostAsync(InventoryTransactionType.QuarantineIn, 200m, StockStatus.Quarantine);
        await PostAsync(InventoryTransactionType.QuarantineRelease, 200m, StockStatus.Available);

        await PostAsync(InventoryTransactionType.StatusChangeOut, 300m, StockStatus.Quarantine);
        await PostAsync(InventoryTransactionType.StatusChangeIn, 300m, StockStatus.Rejected);

        // Only the passing 200 became issuable. The rejected 300 are visible, accounted for, and not
        // available to anybody.
        Assert.Equal(200m, await BalanceAsync(StockStatus.Available));
        Assert.Equal(300m, await BalanceAsync(StockStatus.Rejected));
        Assert.Equal(0m, await BalanceAsync(StockStatus.Quarantine));

        // ---- 4. The rejected quantity goes back to the supplier -------------------------------------------
        var supplierReturn = SupplierReturn.Create(
            _ => "SRN-0001", _supplierId, _warehouseId, SupplierReturnReason.QualityRejection,
            notes: "Batch failed incoming inspection: packaging integrity compromised.");

        _fixture.DbContext.SupplierReturns.Add(supplierReturn);
        await _fixture.DbContext.SaveChangesAsync(CancellationToken.None);

        // Posted as an Issue, which is what SupplierReturnFeature does: the goods leave the building
        // and the ledger records the outbound movement rather than inventing a type for the paperwork.
        await PostAsync(InventoryTransactionType.Issue, 300m, StockStatus.Rejected);

        // Nothing rejected is left in the building, and the stock that passed is untouched by the
        // return -- the two quantities never shared a pool.
        Assert.Equal(0m, await BalanceAsync(StockStatus.Rejected));
        Assert.Equal(200m, await BalanceAsync(StockStatus.Available));
    }

    [Fact]
    public async Task AWhollyRejectedBatch_LeavesNothingAvailable()
    {
        await PostAsync(InventoryTransactionType.Receipt, 500m, StockStatus.PendingInspection);
        await PostAsync(InventoryTransactionType.StatusChangeOut, 500m, StockStatus.PendingInspection);
        await PostAsync(InventoryTransactionType.StatusChangeIn, 500m, StockStatus.Rejected);

        Assert.Equal(0m, await BalanceAsync(StockStatus.Available));
        Assert.Equal(500m, await BalanceAsync(StockStatus.Rejected));
    }

    [Fact]
    public async Task TheLedger_ExplainsEveryStatusTheStockPassedThrough()
    {
        // A quality decision that cannot be reconstructed afterwards is not auditable, which is the
        // whole reason the ledger is append-only.
        await PostAsync(InventoryTransactionType.Receipt, 100m, StockStatus.PendingInspection);
        await PostAsync(InventoryTransactionType.StatusChangeOut, 100m, StockStatus.PendingInspection);
        await PostAsync(InventoryTransactionType.StatusChangeIn, 100m, StockStatus.Quarantine);

        var ledger = await _fixture.DbContext.InventoryTransactions
            .Where(t => t.ItemId == _itemId)
            .ToListAsync(CancellationToken.None);

        Assert.Equal(3, ledger.Count);
        Assert.All(ledger, t => Assert.Equal(_lotId, t.StockLotId));
        Assert.Contains(ledger, t => t.StockStatus == StockStatus.Quarantine);
    }

    public void Dispose() => _fixture.Dispose();
}
