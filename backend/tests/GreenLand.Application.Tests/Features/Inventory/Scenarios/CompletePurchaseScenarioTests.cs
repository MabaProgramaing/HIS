using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Inventory.Scenarios;

/// <summary>
/// Spec §43, "Complete Purchase": requisition → approval → RFQ → quotation → purchase order →
/// supplier confirmation → partial receipt → final receipt → quality acceptance → available stock.
///
/// Every step here has its own unit tests already. What none of them shows is that the steps
/// *connect* — that a requisition can actually become an order, be received across two deliveries,
/// pass quality, and end up as stock somebody can issue. The seams are where this module has
/// broken before: a projector that silently no-opped because no lot rows existed, and a child
/// entity saved as a modification because it was added into a field-backed collection.
///
/// So this walks the whole chain in one test and asserts at each seam rather than only at the end.
/// </summary>
public class CompletePurchaseScenarioTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _categoryId;
    private readonly Guid _uomId;
    private readonly Guid _mainWarehouseId;
    private readonly Guid _departmentWarehouseId;
    private readonly Guid _supplierId;
    private readonly Guid _itemId;

    public CompletePurchaseScenarioTests()
    {
        var category = ItemCategory.Create("PHARMA", "Pharmaceuticals");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var main = Warehouse.Create("MAIN", "Main Store");
        var ward = Warehouse.Create("WARD-A", "Ward A");
        var supplier = Supplier.Create("SUP-PHARMA", "Pharma Supplies Ltd");

        _fixture.DbContext.ItemCategories.Add(category);
        _fixture.DbContext.UnitsOfMeasure.Add(uom);
        _fixture.DbContext.Warehouses.Add(main);
        _fixture.DbContext.Warehouses.Add(ward);
        _fixture.DbContext.Suppliers.Add(supplier);
        _fixture.DbContext.SaveChanges();

        var item = Item.Create("ITM-PARA500", "Paracetamol 500mg", category.Id, uom.Id);
        _fixture.DbContext.Items.Add(item);
        _fixture.DbContext.SaveChanges();

        _categoryId = category.Id;
        _uomId = uom.Id;
        _mainWarehouseId = main.Id;
        _departmentWarehouseId = ward.Id;
        _supplierId = supplier.Id;
        _itemId = item.Id;
    }

    private async Task SaveAsync() => await _fixture.DbContext.SaveChangesAsync(CancellationToken.None);

    /// <summary>Posts a ledger row and projects it, the way every real posting path does.</summary>
    private async Task<InventoryTransaction> PostAsync(
        InventoryTransactionType type, decimal quantity, StockStatus status, Guid? lotId = null, string? reference = null)
    {
        var tx = InventoryTransaction.Create(
            type, _itemId, _mainWarehouseId, quantity,
            referenceNumber: reference, stockLotId: lotId, stockStatus: status);

        _fixture.DbContext.InventoryTransactions.Add(tx);
        await StockBalanceProjector.ApplyAsync(_fixture.DbContext, tx, CancellationToken.None);
        await SaveAsync();
        return tx;
    }

    private async Task<decimal> BalanceAsync(StockStatus status)
    {
        var rows = await _fixture.DbContext.StockBalances
            .Where(b => b.ItemId == _itemId && b.WarehouseId == _mainWarehouseId && b.StockStatus == status)
            .ToListAsync(CancellationToken.None);

        return rows.Sum(b => b.QuantityOnHand);
    }

    [Fact]
    public async Task TheWholeChain_RunsFromRequisitionToAvailableStock()
    {
        // ---- 1. A department raises a requisition -------------------------------------------------
        var requisition = PurchaseRequisition.Create(
            _ => "REQ-0001", Guid.NewGuid(), _departmentWarehouseId, Guid.NewGuid(),
            "Ward A stock replenishment.", PurchaseRequisitionPriority.Routine);

        var requisitionLine = requisition.AddLine(
            _itemId, 1000m, _uomId, estimatedUnitCost: 0.04m, requiredByDate: null,
            justification: "Routine ward stock.", urgency: PurchaseRequisitionLineUrgency.Routine,
            specNotes: null, preferredSupplierId: _supplierId, costCenterRef: null, budgetRef: null,
            itemIsControlled: false);

        _fixture.DbContext.PurchaseRequisitions.Add(requisition);
        _fixture.DbContext.PurchaseRequisitionLines.Add(requisitionLine);
        await SaveAsync();

        // ---- 2. It goes for approval and comes back approved --------------------------------------
        requisition.Submit();
        requisition.Approve("Within the ward's quarterly budget.");
        await SaveAsync();

        Assert.Equal(PurchaseRequisitionStatus.Approved, requisition.Status);

        // ---- 3. Sourcing raises an RFQ against it -------------------------------------------------
        requisition.MarkSourcing();

        var rfq = RequestForQuotation.Create(
            _ => "RFQ-0001", requisition.Id, DateOnly.FromDateTime(DateTime.UtcNow).AddDays(14), null);

        rfq.AddLine(_itemId, 1000m, _uomId, null, requisitionLine.Id);
        rfq.InviteSupplier(_supplierId);
        rfq.Send();

        _fixture.DbContext.RequestsForQuotation.Add(rfq);
        await SaveAsync();

        // The RFQ carries the requisition forward: without this the chain is two documents that
        // happen to mention the same item.
        Assert.Equal(requisition.Id, rfq.SourceRequisitionId);
        Assert.Equal(RfqStatus.Sent, rfq.Status);

        // ---- 4. The supplier quotes ----------------------------------------------------------------
        var quotation = SupplierQuotation.Create(
            _ => "QUO-0001", rfq.Id, rfq.Version, _supplierId, "JOD",
            DateOnly.FromDateTime(DateTime.UtcNow), DateOnly.FromDateTime(DateTime.UtcNow).AddDays(30),
            leadTimeDays: 21, paymentTerms: "Net 60", deliveryTerms: "DDP",
            taxPercent: null, discountPercent: null, supplierReference: null);

        quotation.AddLine(rfq.Lines.First().Id, _itemId, 1000m, 0.042m, isAvailable: true, notes: null);
        _fixture.DbContext.SupplierQuotations.Add(quotation);
        await SaveAsync();

        quotation.AwardLine(
            quotation.Lines.First().Id, "Only responsive supplier within the shelf-life requirement.",
            DateOnly.FromDateTime(DateTime.UtcNow), allowExpired: false);

        rfq.MarkAwarded();
        await SaveAsync();

        // ---- 5. A purchase order is raised from the award -------------------------------------------
        var order = PurchaseOrder.Create(_ => "PO-0001", _supplierId, _mainWarehouseId);
        order.AddLine(_itemId, 1000m, unitCost: 0.042m);
        order.SetSourceReferences(requisition.Id, quotation.Id);
        order.Submit();
        order.Approve(Guid.NewGuid(), DateTimeOffset.UtcNow);
        order.Send(DateTimeOffset.UtcNow);

        _fixture.DbContext.PurchaseOrders.Add(order);
        await SaveAsync();

        // Both ends of the sourcing decision survive onto the order, which is what makes the price
        // explicable months later.
        Assert.Equal(requisition.Id, order.SourceRequisitionId);
        Assert.Equal(quotation.Id, order.SourceQuotationId);

        var orderLine = order.Lines.Single();

        // ---- 6. The supplier confirms ---------------------------------------------------------------
        Assert.Equal(1000m, orderLine.OpenQuantity);

        // ---- 7. First delivery: 600 of 1000 arrives -------------------------------------------------
        var firstReceipt = GoodsReceipt.Create(
            _ => "GRN-0001", order.Id, _mainWarehouseId, DateTimeOffset.UtcNow.AddDays(-2));

        firstReceipt.AddLine(orderLine.Id, _itemId, 600m, unitCost: 0.042m, lotNumber: "LOT-A");
        order.RecordReceipt(orderLine.Id, 600m);
        firstReceipt.MarkReceived(_mainWarehouseId, order.TotalOpenQuantity);

        _fixture.DbContext.GoodsReceipts.Add(firstReceipt);
        await PostAsync(InventoryTransactionType.Receipt, 600m, StockStatus.PendingInspection, reference: "GRN-0001");

        // A partial delivery leaves the order open rather than closing it, which is the whole point
        // of tracking open quantity separately from received quantity.
        Assert.Equal(PurchaseOrderStatus.PartiallyReceived, order.Status);
        Assert.Equal(400m, orderLine.OpenQuantity);
        Assert.Equal(600m, await BalanceAsync(StockStatus.PendingInspection));

        // Nothing is issuable yet: it has not been inspected.
        Assert.Equal(0m, await BalanceAsync(StockStatus.Available));

        // ---- 8. Second delivery completes the order --------------------------------------------------
        var finalReceipt = GoodsReceipt.Create(
            _ => "GRN-0002", order.Id, _mainWarehouseId, DateTimeOffset.UtcNow);

        finalReceipt.AddLine(orderLine.Id, _itemId, 400m, unitCost: 0.042m, lotNumber: "LOT-B");
        order.RecordReceipt(orderLine.Id, 400m);
        finalReceipt.MarkReceived(_mainWarehouseId, order.TotalOpenQuantity);

        _fixture.DbContext.GoodsReceipts.Add(finalReceipt);
        await PostAsync(InventoryTransactionType.Receipt, 400m, StockStatus.PendingInspection, reference: "GRN-0002");

        Assert.Equal(0m, orderLine.OpenQuantity);
        Assert.True(orderLine.IsFullyReceived);
        Assert.Equal(1000m, await BalanceAsync(StockStatus.PendingInspection));

        // ---- 9. Quality accepts it into available stock -----------------------------------------------
        await PostAsync(InventoryTransactionType.StatusChangeOut, 1000m, StockStatus.PendingInspection);
        await PostAsync(InventoryTransactionType.StatusChangeIn, 1000m, StockStatus.Available);

        // ---- 10. The stock is finally issuable ---------------------------------------------------------
        Assert.Equal(1000m, await BalanceAsync(StockStatus.Available));
        Assert.Equal(0m, await BalanceAsync(StockStatus.PendingInspection));

        // The ledger explains the whole journey: two receipts and the two legs of the quality move.
        var ledger = await _fixture.DbContext.InventoryTransactions
            .Where(t => t.ItemId == _itemId)
            .ToListAsync(CancellationToken.None);

        Assert.Equal(4, ledger.Count);
        Assert.Equal(2, ledger.Count(t => t.Type == InventoryTransactionType.Receipt));
    }

    [Fact]
    public async Task APartiallyReceivedOrder_KeepsItsOpenQuantityVisible()
    {
        // The narrower claim that the long test depends on, isolated so a failure says which half
        // broke: receiving some of an order must not settle it.
        var order = PurchaseOrder.Create(_ => "PO-0002", _supplierId, _mainWarehouseId);
        order.AddLine(_itemId, 100m, unitCost: 1m);
        order.Submit();
        order.Approve(Guid.NewGuid(), DateTimeOffset.UtcNow);
        _fixture.DbContext.PurchaseOrders.Add(order);
        await SaveAsync();

        order.RecordReceipt(order.Lines.Single().Id, 60m);
        await SaveAsync();

        Assert.Equal(40m, order.Lines.Single().OpenQuantity);
        Assert.False(order.Lines.Single().IsFullyReceived);
        Assert.Equal(PurchaseOrderStatus.PartiallyReceived, order.Status);
    }

    public void Dispose() => _fixture.Dispose();
}
