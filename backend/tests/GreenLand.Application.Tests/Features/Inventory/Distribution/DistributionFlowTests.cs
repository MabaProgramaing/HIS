using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Inventory.DepartmentRequisitions;
using GreenLand.Application.Features.Inventory.Picking;
using GreenLand.Application.Features.Inventory.StockTransfers;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Inventory.Distribution;

/// <summary>
/// Covers the spec's "Partial Department Fulfillment" and "Transfer Discrepancy" scenarios, plus the
/// two-step custody handover that both depend on.
/// </summary>
public class DistributionFlowTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeDateTimeProvider _clock = new();

    // Expiry dates relative to today, never fixed ones: the suggestion skips lots that have expired,
    // so a hard-coded 2026-10-01 lot stopped being suggested on that very day and three tests went red.
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.UtcNow);
    private static readonly DateOnly SoonExpiry = Today.AddYears(1);
    private static readonly DateOnly LaterExpiry = Today.AddYears(2);

    private readonly Guid _itemId;
    private readonly Guid _mainWarehouseId;
    private readonly Guid _wardWarehouseId;

    // Relative to today rather than typed in. Every lot here only has to expire in a known order
    // and still be usable; written as literals, the near one (2026-10-01) quietly became an expired
    // lot on 2026-10-02 -- which the pick suggestion correctly skips -- and three tests started
    // failing on a morning nobody had changed anything. FakeDateTimeProvider follows the real
    // clock, so there is no frozen "now" for a literal to sit beside.
    private static readonly DateOnly SoonExpiry = DateOnly.FromDateTime(DateTime.UtcNow).AddMonths(1);
    private static readonly DateOnly LaterExpiry = DateOnly.FromDateTime(DateTime.UtcNow).AddYears(1);

    private static readonly Guid PickerId = Guid.NewGuid();
    private static readonly Guid ReceiverId = Guid.NewGuid();

    public DistributionFlowTests()
    {
        var category = ItemCategory.Create("CAT1", "Category 1");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var item = Item.Create("ITEM1", "Item One", category.Id, uom.Id);
        var main = Warehouse.Create("MAIN", "Main Store");
        var ward = Warehouse.Create("WARD", "Ward Store");

        _fixture.DbContext.ItemCategories.Add(category);
        _fixture.DbContext.UnitsOfMeasure.Add(uom);
        _fixture.DbContext.Items.Add(item);
        _fixture.DbContext.Warehouses.Add(main);
        _fixture.DbContext.Warehouses.Add(ward);
        _fixture.DbContext.SaveChanges();

        _itemId = item.Id;
        _mainWarehouseId = main.Id;
        _wardWarehouseId = ward.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private async Task StockOnHandAsync(decimal quantity, Guid warehouseId, Guid? stockLotId = null)
    {
        var receipt = InventoryTransaction.Create(
            InventoryTransactionType.Receipt, _itemId, warehouseId, quantity,
            stockLotId: stockLotId, stockStatus: StockStatus.Available);

        await _fixture.UnitOfWork.Repository<InventoryTransaction>().AddAsync(receipt, CancellationToken.None);
        await StockBalanceProjector.ApplyAsync(_fixture.DbContext, receipt, CancellationToken.None);
        await _fixture.UnitOfWork.SaveChangesAsync(CancellationToken.None);

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private async Task<decimal> BalanceAsync(Guid warehouseId, StockStatus status) =>
        await _fixture.DbContext.StockBalances.AsNoTracking()
            .Where(b => b.ItemId == _itemId && b.WarehouseId == warehouseId && b.StockStatus == status)
            .SumAsync(b => b.QuantityOnHand);

    private FakeCurrentUserService User(Guid userId) => new() { UserId = userId };

    private PickLotSuggestionService SuggestionService() => new(_fixture.DbContext, _clock);

    /// <summary>Raises a requisition and approves it, ready for picking.</summary>
    private async Task<Guid> ApprovedRequisitionAsync(decimal quantity)
    {
        var create = new CreateDepartmentRequisitionCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, _fixture.DocumentNumberGenerator, User(Guid.NewGuid()));

        var created = await create.Handle(
            new CreateDepartmentRequisitionCommand(
                _wardWarehouseId, _mainWarehouseId,
                [new CreateDepartmentRequisitionLineInput(_itemId, quantity)]),
            CancellationToken.None);

        Assert.True(created.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var approve = new ApproveDepartmentRequisitionCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);
        var approved = await approve.Handle(new ApproveDepartmentRequisitionCommand(created.Value, true), CancellationToken.None);

        Assert.True(approved.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        return created.Value;
    }

    private async Task<Guid> GeneratePickListAsync(Guid requisitionId)
    {
        var handler = new GeneratePickListCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, _fixture.DocumentNumberGenerator, SuggestionService());

        var result = await handler.Handle(new GeneratePickListCommand(requisitionId, PickerId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        return result.Value;
    }

    [Fact]
    public async Task PartialDepartmentFulfilment_LeavesAnExplicitBackorderThatLaterCloses()
    {
        // The main store holds 6 against a request for 10 -- the spec's partial-fulfilment case.
        await StockOnHandAsync(6m, _mainWarehouseId);

        var requisitionId = await ApprovedRequisitionAsync(10m);
        var pickListId = await GeneratePickListAsync(requisitionId);

        var pickLineId = await _fixture.DbContext.PickLines.AsNoTracking()
            .Where(l => l.PickListId == pickListId).Select(l => l.Id).FirstAsync();

        var confirm = new ConfirmPickCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock, User(PickerId));
        var confirmed = await confirm.Handle(new ConfirmPickCommand(pickListId, pickLineId, 6m), CancellationToken.None);
        Assert.True(confirmed.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var issue = new CompletePickAndIssueCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, _clock, _fixture.ConcurrencyLock, User(PickerId));

        var issued = await issue.Handle(new CompletePickAndIssueCommand(pickListId), CancellationToken.None);
        Assert.True(issued.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        // Stock left the main store and is in transit -- usable by neither side yet.
        Assert.Equal(0m, await BalanceAsync(_mainWarehouseId, StockStatus.Available));
        Assert.Equal(6m, await BalanceAsync(_wardWarehouseId, StockStatus.InTransit));
        Assert.Equal(0m, await BalanceAsync(_wardWarehouseId, StockStatus.Available));

        var afterIssue = await _fixture.DbContext.DepartmentRequisitions.AsNoTracking()
            .Include(r => r.Lines).FirstAsync(r => r.Id == requisitionId);

        Assert.Equal(DepartmentRequisitionStatus.InTransit, afterIssue.Status);
        Assert.Equal(4m, afterIssue.TotalOutstandingQuantity);
        Assert.True(afterIssue.HasBackorder);

        var receive = new ConfirmRequisitionReceiptCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, _clock, _fixture.ConcurrencyLock, User(ReceiverId));

        var received = await receive.Handle(new ConfirmRequisitionReceiptCommand(requisitionId), CancellationToken.None);
        Assert.True(received.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        // Confirming receipt is what finally makes the stock usable on the ward.
        Assert.Equal(0m, await BalanceAsync(_wardWarehouseId, StockStatus.InTransit));
        Assert.Equal(6m, await BalanceAsync(_wardWarehouseId, StockStatus.Available));

        // The backorder is still open, and closing it requires saying what happened to the shortfall.
        var close = new CloseDepartmentRequisitionCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);
        var closedWithoutReason = await close.Handle(new CloseDepartmentRequisitionCommand(requisitionId, null), CancellationToken.None);
        Assert.True(closedWithoutReason.IsFailure);
        _fixture.DbContext.ChangeTracker.Clear();

        var writeOff = new RecordUnfulfilledQuantityCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);
        var lineId = await _fixture.DbContext.DepartmentRequisitionLines.AsNoTracking()
            .Where(l => l.DepartmentRequisitionId == requisitionId).Select(l => l.Id).FirstAsync();

        var wroteOff = await writeOff.Handle(
            new RecordUnfulfilledQuantityCommand(requisitionId, lineId, 4m, "Main store out of stock."), CancellationToken.None);
        Assert.True(wroteOff.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var closed = await close.Handle(new CloseDepartmentRequisitionCommand(requisitionId, null), CancellationToken.None);
        Assert.True(closed.IsSuccess);

        var final = await _fixture.DbContext.DepartmentRequisitions.AsNoTracking()
            .Include(r => r.Lines).FirstAsync(r => r.Id == requisitionId);

        Assert.Equal(DepartmentRequisitionStatus.Closed, final.Status);
        Assert.Equal(0m, final.TotalOutstandingQuantity);
        Assert.Equal("Main store out of stock.", final.Lines.First().UnfulfilledReason);
    }

    [Fact]
    public async Task PickSuggestion_ProposesTheNearestExpiryLot()
    {
        var soonLot = StockLot.Create(_itemId, "LOT-SOON", SoonExpiry);
        var laterLot = StockLot.Create(_itemId, "LOT-LATER", LaterExpiry);

        _fixture.DbContext.StockLots.Add(soonLot);
        _fixture.DbContext.StockLots.Add(laterLot);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        // Deliberately stock the later-expiring lot first, so ordering cannot pass by accident.
        await StockOnHandAsync(10m, _mainWarehouseId, laterLot.Id);
        await StockOnHandAsync(10m, _mainWarehouseId, soonLot.Id);

        var requisitionId = await ApprovedRequisitionAsync(5m);
        var pickListId = await GeneratePickListAsync(requisitionId);

        var pickLine = await _fixture.DbContext.PickLines.AsNoTracking().FirstAsync(l => l.PickListId == pickListId);

        Assert.Equal(soonLot.Id, pickLine.SuggestedStockLotId);
        Assert.Equal("LOT-SOON", pickLine.SuggestedLotNumber);
    }

    [Fact]
    public async Task ConfirmPick_WithADifferentLotAndNoReason_IsRejected()
    {
        var suggested = StockLot.Create(_itemId, "LOT-A", SoonExpiry);
        var other = StockLot.Create(_itemId, "LOT-B", LaterExpiry);

        _fixture.DbContext.StockLots.Add(suggested);
        _fixture.DbContext.StockLots.Add(other);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        await StockOnHandAsync(10m, _mainWarehouseId, suggested.Id);

        var requisitionId = await ApprovedRequisitionAsync(5m);
        var pickListId = await GeneratePickListAsync(requisitionId);
        var pickLineId = await _fixture.DbContext.PickLines.AsNoTracking()
            .Where(l => l.PickListId == pickListId).Select(l => l.Id).FirstAsync();

        var confirm = new ConfirmPickCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock, User(PickerId));

        var result = await confirm.Handle(
            new ConfirmPickCommand(pickListId, pickLineId, 5m, PickedStockLotId: other.Id), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PickList.OverrideReasonRequired", result.FirstError.Code);
    }

    [Fact]
    public async Task Issue_PostsTheLotThePickerActuallyTook()
    {
        var suggested = StockLot.Create(_itemId, "LOT-A", SoonExpiry);
        var taken = StockLot.Create(_itemId, "LOT-B", LaterExpiry);

        _fixture.DbContext.StockLots.Add(suggested);
        _fixture.DbContext.StockLots.Add(taken);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        await StockOnHandAsync(5m, _mainWarehouseId, suggested.Id);
        await StockOnHandAsync(5m, _mainWarehouseId, taken.Id);

        var requisitionId = await ApprovedRequisitionAsync(5m);
        var pickListId = await GeneratePickListAsync(requisitionId);
        var pickLineId = await _fixture.DbContext.PickLines.AsNoTracking()
            .Where(l => l.PickListId == pickListId).Select(l => l.Id).FirstAsync();

        var confirm = new ConfirmPickCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock, User(PickerId));
        await confirm.Handle(
            new ConfirmPickCommand(pickListId, pickLineId, 5m, PickedStockLotId: taken.Id, PickedLotNumber: "LOT-B",
                OverrideReason: "Suggested lot was on the top shelf."),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var issue = new CompletePickAndIssueCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, _clock, _fixture.ConcurrencyLock, User(PickerId));

        var issued = await issue.Handle(new CompletePickAndIssueCommand(pickListId), CancellationToken.None);
        Assert.True(issued.IsSuccess);

        // The traceability record must follow the physical stock, not the suggestion.
        var outLeg = await _fixture.DbContext.InventoryTransactions.AsNoTracking()
            .FirstAsync(t => t.Type == InventoryTransactionType.TransferInTransitOut);

        Assert.Equal(taken.Id, outLeg.StockLotId);
        Assert.Equal(5m, await BalanceAsync(_mainWarehouseId, StockStatus.Available));
    }

    [Fact]
    public async Task TransferDiscrepancy_DispatchTenReceiveNine_LeavesTheShortfallInTransitUntilResolved()
    {
        await StockOnHandAsync(10m, _mainWarehouseId);

        var create = new CreateStockTransferCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, _fixture.DocumentNumberGenerator, User(Guid.NewGuid()));

        var created = await create.Handle(
            new CreateStockTransferCommand(
                _mainWarehouseId, _wardWarehouseId, [new CreateStockTransferLineInput(_itemId, 10m)]),
            CancellationToken.None);

        Assert.True(created.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var approve = new ApproveStockTransferCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);
        await approve.Handle(new ApproveStockTransferCommand(created.Value, true), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var lineId = await _fixture.DbContext.StockTransferLines.AsNoTracking()
            .Where(l => l.StockTransferId == created.Value).Select(l => l.Id).FirstAsync();

        var dispatch = new DispatchStockTransferCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, _clock, _fixture.ConcurrencyLock, User(PickerId));

        var dispatched = await dispatch.Handle(
            new DispatchStockTransferCommand(created.Value, [new DispatchLineInput(lineId, 10m)]), CancellationToken.None);
        Assert.True(dispatched.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.Equal(0m, await BalanceAsync(_mainWarehouseId, StockStatus.Available));
        Assert.Equal(10m, await BalanceAsync(_wardWarehouseId, StockStatus.InTransit));

        var receive = new ReceiveStockTransferCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, _clock, _fixture.ConcurrencyLock, User(ReceiverId));

        var received = await receive.Handle(
            new ReceiveStockTransferCommand(created.Value, [new ReceiveLineInput(lineId, 9m)]), CancellationToken.None);
        Assert.True(received.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        // Nine arrived and are usable; the tenth is still in transit as a recorded variance.
        Assert.Equal(9m, await BalanceAsync(_wardWarehouseId, StockStatus.Available));
        Assert.Equal(1m, await BalanceAsync(_wardWarehouseId, StockStatus.InTransit));

        var afterReceipt = await _fixture.DbContext.StockTransfers.AsNoTracking()
            .Include(t => t.Lines).FirstAsync(t => t.Id == created.Value);

        Assert.True(afterReceipt.HasDiscrepancy);
        Assert.Equal(1m, afterReceipt.TotalVarianceQuantity);

        // Closing is blocked until somebody accounts for the missing unit.
        var close = new CloseStockTransferCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);
        var blocked = await close.Handle(new CloseStockTransferCommand(created.Value), CancellationToken.None);
        Assert.True(blocked.IsFailure);
        _fixture.DbContext.ChangeTracker.Clear();

        var resolve = new ResolveTransferDiscrepancyCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, _fixture.ConcurrencyLock);

        var resolved = await resolve.Handle(
            new ResolveTransferDiscrepancyCommand(created.Value, lineId, TransferDiscrepancyResolution.WrittenOff, "Lost in transit."),
            CancellationToken.None);
        Assert.True(resolved.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        // Writing off clears the phantom in-transit quantity at the destination.
        Assert.Equal(0m, await BalanceAsync(_wardWarehouseId, StockStatus.InTransit));

        var closed = await close.Handle(new CloseStockTransferCommand(created.Value), CancellationToken.None);
        Assert.True(closed.IsSuccess);
    }

    [Fact]
    public async Task Receive_ByTheDispatcher_IsRejected()
    {
        await StockOnHandAsync(10m, _mainWarehouseId);

        var create = new CreateStockTransferCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, _fixture.DocumentNumberGenerator, User(Guid.NewGuid()));

        var created = await create.Handle(
            new CreateStockTransferCommand(
                _mainWarehouseId, _wardWarehouseId, [new CreateStockTransferLineInput(_itemId, 10m)]),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var approve = new ApproveStockTransferCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);
        await approve.Handle(new ApproveStockTransferCommand(created.Value, true), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var lineId = await _fixture.DbContext.StockTransferLines.AsNoTracking()
            .Where(l => l.StockTransferId == created.Value).Select(l => l.Id).FirstAsync();

        var dispatch = new DispatchStockTransferCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, _clock, _fixture.ConcurrencyLock, User(PickerId));

        await dispatch.Handle(
            new DispatchStockTransferCommand(created.Value, [new DispatchLineInput(lineId, 10m)]), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var receive = new ReceiveStockTransferCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, _clock, _fixture.ConcurrencyLock, User(PickerId));

        var result = await receive.Handle(
            new ReceiveStockTransferCommand(created.Value, [new ReceiveLineInput(lineId, 10m)]), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("StockTransfer.CannotReceive", result.FirstError.Code);
    }

    [Fact]
    public async Task Dispatch_BeyondAvailableStock_MovesNothing()
    {
        await StockOnHandAsync(5m, _mainWarehouseId);

        var create = new CreateStockTransferCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, _fixture.DocumentNumberGenerator, User(Guid.NewGuid()));

        var created = await create.Handle(
            new CreateStockTransferCommand(
                _mainWarehouseId, _wardWarehouseId, [new CreateStockTransferLineInput(_itemId, 10m)]),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var approve = new ApproveStockTransferCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);
        await approve.Handle(new ApproveStockTransferCommand(created.Value, true), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var lineId = await _fixture.DbContext.StockTransferLines.AsNoTracking()
            .Where(l => l.StockTransferId == created.Value).Select(l => l.Id).FirstAsync();

        var dispatch = new DispatchStockTransferCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, _clock, _fixture.ConcurrencyLock, User(PickerId));

        var result = await dispatch.Handle(
            new DispatchStockTransferCommand(created.Value, [new DispatchLineInput(lineId, 10m)]), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("StockTransfer.InsufficientStock", result.FirstError.Code);

        // The check runs before anything posts, so the source is untouched.
        Assert.Equal(5m, await BalanceAsync(_mainWarehouseId, StockStatus.Available));
        Assert.Equal(0m, await BalanceAsync(_wardWarehouseId, StockStatus.InTransit));
    }

    [Fact]
    public async Task GeneratePickList_ForAnUnapprovedRequisition_IsRejected()
    {
        await StockOnHandAsync(10m, _mainWarehouseId);

        var create = new CreateDepartmentRequisitionCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, _fixture.DocumentNumberGenerator, User(Guid.NewGuid()));

        var created = await create.Handle(
            new CreateDepartmentRequisitionCommand(
                _wardWarehouseId, _mainWarehouseId, [new CreateDepartmentRequisitionLineInput(_itemId, 5m)]),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var generate = new GeneratePickListCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, _fixture.DocumentNumberGenerator, SuggestionService());

        var result = await generate.Handle(new GeneratePickListCommand(created.Value), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PickList.RequisitionNotApproved", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();

    [Fact]
    public async Task ConfirmPick_OverrideWithoutThePermission_IsRejected()
    {
        var suggested = StockLot.Create(_itemId, "LOT-A", SoonExpiry);
        var other = StockLot.Create(_itemId, "LOT-B", LaterExpiry);

        _fixture.DbContext.StockLots.Add(suggested);
        _fixture.DbContext.StockLots.Add(other);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        await StockOnHandAsync(10m, _mainWarehouseId, suggested.Id);

        var requisitionId = await ApprovedRequisitionAsync(5m);
        var pickListId = await GeneratePickListAsync(requisitionId);
        var pickLineId = await _fixture.DbContext.PickLines.AsNoTracking()
            .Where(l => l.PickListId == pickListId).Select(l => l.Id).FirstAsync();

        // A picker with every permission except the override one.
        var restricted = new FakeCurrentUserService
        {
            UserId = PickerId,
            GrantedPermissions = ["inventory:picking:write"],
        };

        var confirm = new ConfirmPickCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock, restricted);

        var result = await confirm.Handle(
            new ConfirmPickCommand(pickListId, pickLineId, 5m,
                PickedStockLotId: other.Id, OverrideReason: "Suggested lot was on the top shelf."),
            CancellationToken.None);

        // A reason documents the deviation; the permission decides who may make it at all.
        Assert.True(result.IsFailure);
        Assert.Equal("PickList.OverrideNotPermitted", result.FirstError.Code);
    }

    [Fact]
    public async Task ConfirmPick_OfAnExpiredLot_IsRejectedEvenWhenNamedDirectly()
    {
        var good = StockLot.Create(_itemId, "LOT-GOOD", LaterExpiry);
        var expired = StockLot.Create(_itemId, "LOT-EXPIRED", new DateOnly(2020, 1, 1));

        _fixture.DbContext.StockLots.Add(good);
        _fixture.DbContext.StockLots.Add(expired);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        await StockOnHandAsync(10m, _mainWarehouseId, good.Id);
        await StockOnHandAsync(10m, _mainWarehouseId, expired.Id);

        var requisitionId = await ApprovedRequisitionAsync(5m);
        var pickListId = await GeneratePickListAsync(requisitionId);
        var pickLineId = await _fixture.DbContext.PickLines.AsNoTracking()
            .Where(l => l.PickListId == pickListId).Select(l => l.Id).FirstAsync();

        var confirm = new ConfirmPickCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock, User(PickerId));

        var result = await confirm.Handle(
            new ConfirmPickCommand(pickListId, pickLineId, 5m,
                PickedStockLotId: expired.Id, OverrideReason: "Closest to the door."),
            CancellationToken.None);

        // Naming a lot directly must not route around the eligibility rules.
        Assert.True(result.IsFailure);
        Assert.Equal("PickList.LotExpired", result.FirstError.Code);
    }

    [Fact]
    public async Task ConfirmPick_OfARecalledLot_IsRejected()
    {
        var good = StockLot.Create(_itemId, "LOT-GOOD", LaterExpiry);
        var recalled = StockLot.Create(_itemId, "LOT-RECALLED", LaterExpiry);
        recalled.BlockForRecall();

        _fixture.DbContext.StockLots.Add(good);
        _fixture.DbContext.StockLots.Add(recalled);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        await StockOnHandAsync(10m, _mainWarehouseId, good.Id);
        await StockOnHandAsync(10m, _mainWarehouseId, recalled.Id);

        var requisitionId = await ApprovedRequisitionAsync(5m);
        var pickListId = await GeneratePickListAsync(requisitionId);
        var pickLineId = await _fixture.DbContext.PickLines.AsNoTracking()
            .Where(l => l.PickListId == pickListId).Select(l => l.Id).FirstAsync();

        var confirm = new ConfirmPickCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock, User(PickerId));

        var result = await confirm.Handle(
            new ConfirmPickCommand(pickListId, pickLineId, 5m,
                PickedStockLotId: recalled.Id, OverrideReason: "Front of the shelf."),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PickList.LotRecallBlocked", result.FirstError.Code);
    }
}
