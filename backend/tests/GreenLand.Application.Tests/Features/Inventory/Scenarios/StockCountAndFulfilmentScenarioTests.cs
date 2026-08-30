using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Inventory.Scenarios;

/// <summary>
/// Two more §43 scenarios.
///
/// **Stock Count**: blind count → variance → recount → authorised adjustment → ledger
/// reconciliation. Phase 4 added the count type, the blind flag and recount; nothing yet showed the
/// whole sequence works, or that the correction goes through a controlled adjustment rather than by
/// editing a balance — which §23.2 requires explicitly.
///
/// **Partial Department Fulfilment**: a request larger than availability issues what there is and
/// leaves the shortfall visible as a backorder. The failure mode worth guarding is the quiet one:
/// silently issuing less than asked and calling the request complete.
/// </summary>
public class StockCountAndFulfilmentScenarioTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _mainWarehouseId;
    private readonly Guid _wardWarehouseId;
    private readonly Guid _itemId;

    public StockCountAndFulfilmentScenarioTests()
    {
        var category = ItemCategory.Create("CONS", "Consumables");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var main = Warehouse.Create("MAIN", "Main Store");
        var ward = Warehouse.Create("WARD-A", "Ward A");

        _fixture.DbContext.ItemCategories.Add(category);
        _fixture.DbContext.UnitsOfMeasure.Add(uom);
        _fixture.DbContext.Warehouses.Add(main);
        _fixture.DbContext.Warehouses.Add(ward);
        _fixture.DbContext.SaveChanges();

        var item = Item.Create("ITM-SYR", "Syringe 5ml", category.Id, uom.Id);
        _fixture.DbContext.Items.Add(item);
        _fixture.DbContext.SaveChanges();

        _mainWarehouseId = main.Id;
        _wardWarehouseId = ward.Id;
        _itemId = item.Id;
    }

    private async Task PostAsync(InventoryTransactionType type, decimal quantity, StockStatus status = StockStatus.Available)
    {
        var tx = InventoryTransaction.Create(type, _itemId, _mainWarehouseId, quantity, stockStatus: status);

        _fixture.DbContext.InventoryTransactions.Add(tx);
        await StockBalanceProjector.ApplyAsync(_fixture.DbContext, tx, CancellationToken.None);
        await _fixture.DbContext.SaveChangesAsync(CancellationToken.None);
    }

    private async Task<decimal> AvailableAsync()
    {
        var rows = await _fixture.DbContext.StockBalances
            .Where(b => b.ItemId == _itemId && b.WarehouseId == _mainWarehouseId && b.StockStatus == StockStatus.Available)
            .ToListAsync(CancellationToken.None);

        return rows.Sum(b => b.QuantityOnHand);
    }

    // ================================================================================================
    // Stock Count (spec §43, §23)
    // ================================================================================================

    [Fact]
    public async Task ABlindCount_RunsThroughVarianceRecountAndAnAuthorisedAdjustment()
    {
        // ---- 1. The ledger says 500 are on the shelf ------------------------------------------------
        await PostAsync(InventoryTransactionType.OpeningBalance, 500m);
        Assert.Equal(500m, await AvailableAsync());

        // ---- 2. A blind count is planned against that baseline ----------------------------------------
        var count = CycleCount.Create(
            _ => "CC-0001", _mainWarehouseId, DateOnly.FromDateTime(DateTime.UtcNow),
            notes: "Quarter-end count of the consumables shelf.");

        count.Configure(StockCountType.FullInventoryCount, isBlind: true);
        count.AddLine(_itemId, 500m);
        _fixture.DbContext.CycleCounts.Add(count);
        await _fixture.DbContext.SaveChangesAsync(CancellationToken.None);

        // The baseline is still recorded -- blind means the counter does not see it, not that the
        // system forgets it. Without it there would be nothing to compute a variance against.
        Assert.True(count.IsBlind);
        Assert.Equal(500m, count.Lines.Single().ExpectedQuantity);

        // ---- 3. The counter finds 480 -----------------------------------------------------------------
        count.Start(resnapshotExpectedQuantities: false);
        var line = count.Lines.Single();
        count.RecordCount(line.Id, 480m);
        await _fixture.DbContext.SaveChangesAsync(CancellationToken.None);

        Assert.Equal(-20m, line.Variance);

        // ---- 4. A 20-unit variance is recounted --------------------------------------------------------
        count.Recount(line.Id, 480m, "Variance of 20 on a tracked item; recounted with a supervisor.");
        await _fixture.DbContext.SaveChangesAsync(CancellationToken.None);

        // The recount agrees, which is what turns a suspected miscount into a confirmed loss. Both
        // figures survive, because the pair is the evidence.
        Assert.Equal(480m, line.FirstCountedQuantity);
        Assert.Equal(480m, line.CountedQuantity);
        Assert.Equal(-20m, line.Variance);
        Assert.True(line.WasRecounted);

        count.Complete();
        await _fixture.DbContext.SaveChangesAsync(CancellationToken.None);

        // ---- 5. The correction goes through a controlled adjustment ------------------------------------
        // §23.2: "final variance correction is performed through a separate controlled Inventory
        // Adjustment, not by editing balances directly."
        var adjustment = InventoryAdjustment.Create(
            _ => "ADJ-0001", _mainWarehouseId, count.Id, "Confirmed shortfall from blind count CC-0001.");

        adjustment.AddLine(
            _itemId, null, null, StockStatus.Available,
            beforeQuantity: 500m, afterQuantity: 480m,
            reasonCode: "COUNT_VARIANCE", valueImpact: null,
            note: "Recount confirmed 480 against a ledger balance of 500.");

        adjustment.Propose();
        adjustment.Authorize();

        _fixture.DbContext.InventoryAdjustments.Add(adjustment);
        await _fixture.DbContext.SaveChangesAsync(CancellationToken.None);

        // Authorising is a distinct step from proposing: a storekeeper who counts short should not be
        // the one who signs the loss off.
        Assert.Equal(InventoryAdjustmentStatus.Authorized, adjustment.Status);
        Assert.Equal(count.Id, adjustment.SourceCountId);

        // ---- 6. Posting it reconciles the ledger to the count -------------------------------------------
        await PostAsync(InventoryTransactionType.NegativeAdjustment, 20m);
        adjustment.MarkPosted(DateTimeOffset.UtcNow);
        await _fixture.DbContext.SaveChangesAsync(CancellationToken.None);

        Assert.Equal(480m, await AvailableAsync());

        // The correction is a ledger row like any other, so the shortfall is explicable rather than
        // a balance that quietly changed.
        var ledger = await _fixture.DbContext.InventoryTransactions
            .Where(t => t.ItemId == _itemId)
            .ToListAsync(CancellationToken.None);

        Assert.Contains(ledger, t => t.Type == InventoryTransactionType.NegativeAdjustment && t.Quantity == 20m);
    }

    [Fact]
    public async Task ABlindCountThatAgrees_ProducesNoVariance()
    {
        await PostAsync(InventoryTransactionType.OpeningBalance, 500m);

        var count = CycleCount.Create(_ => "CC-0002", _mainWarehouseId, DateOnly.FromDateTime(DateTime.UtcNow));
        count.Configure(StockCountType.SpotCount, isBlind: true);
        count.AddLine(_itemId, 500m);
        _fixture.DbContext.CycleCounts.Add(count);
        await _fixture.DbContext.SaveChangesAsync(CancellationToken.None);

        count.Start(resnapshotExpectedQuantities: false);
        count.RecordCount(count.Lines.Single().Id, 500m);
        count.Complete();
        await _fixture.DbContext.SaveChangesAsync(CancellationToken.None);

        Assert.Equal(0m, count.Lines.Single().Variance);
        Assert.False(count.Lines.Single().WasRecounted);
        Assert.Equal(500m, await AvailableAsync());
    }

    // ================================================================================================
    // Partial Department Fulfilment (spec §43)
    // ================================================================================================

    [Fact]
    public async Task ARequestBeyondAvailability_IssuesWhatThereIsAndKeepsTheShortfallVisible()
    {
        // ---- 1. The store has 30; the ward asks for 100 -----------------------------------------------
        await PostAsync(InventoryTransactionType.OpeningBalance, 30m);

        var requisition = DepartmentRequisition.Create(
            _ => "DR-0001", _wardWarehouseId, _mainWarehouseId,
            DepartmentRequisitionPriority.Routine);

        var line = requisition.AddLine(_itemId, 100m, "Ward A weekly top-up.");
        _fixture.DbContext.DepartmentRequisitions.Add(requisition);
        await _fixture.DbContext.SaveChangesAsync(CancellationToken.None);

        requisition.Submit();
        requisition.RecordApprovalOutcome(approved: true);
        requisition.StartPicking();
        await _fixture.DbContext.SaveChangesAsync(CancellationToken.None);

        // ---- 2. Only 30 can be issued -------------------------------------------------------------------
        requisition.RecordIssue(line.Id, 30m);
        requisition.MarkIssued(Guid.NewGuid(), DateTimeOffset.UtcNow);
        await PostAsync(InventoryTransactionType.Issue, 30m);
        await _fixture.DbContext.SaveChangesAsync(CancellationToken.None);

        // The shortfall stays on the document as an outstanding quantity rather than the request
        // being quietly treated as satisfied. This is the failure mode the scenario exists to catch.
        Assert.Equal(30m, line.IssuedQuantity);
        Assert.Equal(70m, line.OutstandingQuantity);
        Assert.True(requisition.HasBackorder);
        Assert.Equal(0m, await AvailableAsync());

        // ---- 3. The ward receives what was sent, and the shortfall survives the handover ------------------
        requisition.ConfirmReceipt(Guid.NewGuid(), DateTimeOffset.UtcNow);
        await _fixture.DbContext.SaveChangesAsync(CancellationToken.None);

        // Confirming receipt does not quietly settle the outstanding 70. A dispatched document is
        // closed to further issuing -- the domain refuses a second RecordIssue against it -- so the
        // backorder has to remain visible rather than being absorbed by the handover.
        Assert.Equal(70m, line.OutstandingQuantity);
        Assert.True(requisition.HasBackorder);

        // ---- 4. Stock arrives and the remainder is requested again -----------------------------------------
        await PostAsync(InventoryTransactionType.Receipt, 200m);

        var followUp = DepartmentRequisition.Create(
            _ => "DR-0001-B", _wardWarehouseId, _mainWarehouseId);

        var followUpLine = followUp.AddLine(_itemId, 70m, "Balance of DR-0001, unfilled at the time.");
        _fixture.DbContext.DepartmentRequisitions.Add(followUp);
        await _fixture.DbContext.SaveChangesAsync(CancellationToken.None);

        followUp.Submit();
        followUp.RecordApprovalOutcome(approved: true);
        followUp.StartPicking();
        followUp.RecordIssue(followUpLine.Id, 70m);
        followUp.MarkIssued(Guid.NewGuid(), DateTimeOffset.UtcNow);
        await PostAsync(InventoryTransactionType.Issue, 70m);
        await _fixture.DbContext.SaveChangesAsync(CancellationToken.None);

        Assert.Equal(70m, followUpLine.IssuedQuantity);
        Assert.False(followUp.HasBackorder);
        Assert.Equal(130m, await AvailableAsync());
    }

    [Fact]
    public async Task AnUnfulfillableRemainder_CanBeClosedWithAReasonRatherThanLeftOpenForever()
    {
        await PostAsync(InventoryTransactionType.OpeningBalance, 30m);

        var requisition = DepartmentRequisition.Create(
            _ => "DR-0002", _wardWarehouseId, _mainWarehouseId);

        var line = requisition.AddLine(_itemId, 100m);
        _fixture.DbContext.DepartmentRequisitions.Add(requisition);
        await _fixture.DbContext.SaveChangesAsync(CancellationToken.None);

        requisition.Submit();
        requisition.RecordApprovalOutcome(approved: true);
        requisition.StartPicking();
        requisition.RecordIssue(line.Id, 30m);
        requisition.MarkIssued(Guid.NewGuid(), DateTimeOffset.UtcNow);

        // A backorder nobody can fill has to be closable with an explanation, or the ward's open
        // requisition list fills with requests that will never be met.
        requisition.RecordUnfulfilled(line.Id, 70m, "Item discontinued; a substitute was ordered instead.");
        await _fixture.DbContext.SaveChangesAsync(CancellationToken.None);

        Assert.False(requisition.HasBackorder);
        Assert.Equal(30m, line.IssuedQuantity);
    }

    public void Dispose() => _fixture.Dispose();
}
