using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Inventory.GoodsReceipts.Commands.CreateGoodsReceipt;
using GreenLand.Application.Features.Inventory.GoodsReceipts.Commands.VoidGoodsReceipt;
using GreenLand.Application.Features.Inventory.Ledger.Queries.GetStockBalance;
using GreenLand.Application.Features.Inventory.WarehouseTransfers.Commands.CreateWarehouseTransfer;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Tests.Features.Inventory;

/// <summary>
/// Advisory-lock ORDER, which is the whole of deadlock freedom in this module (HIS-162).
///
/// <para>
/// A handler that takes one lock cannot deadlock with itself. A handler that takes several in a loop
/// can: two operations each holding the other's next lock wait forever. The only defence is that every
/// caller asks for the same pairs in the same sequence -- then one simply waits, and proceeds.
/// </para>
///
/// <para>
/// <b>Why the tests are shaped like this.</b> A real deadlock cannot be reproduced on SQLite (no
/// advisory locks) and would not be reproducible on Postgres either -- two contenders serialise by luck
/// far more often than they collide, which is exactly what makes the bug survive test suites. So what is
/// asserted is the property that makes the deadlock impossible rather than the deadlock itself: submit
/// the same work in two different orders and compare the <em>lock sequences the handler asked for</em>.
/// Equal sequences mean no cycle can form. That assertion fails loudly on the code as it stood before
/// this task, which a "both requests succeeded" assertion would not have.
/// </para>
/// </summary>
public class ConcurrencyLockOrderingTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeDateTimeProvider _dateTimeProvider = new();
    private readonly Guid _warehouseId;
    private readonly Guid _otherWarehouseId;
    private readonly Guid _supplierId;

    /// <summary>Three items, deliberately created so that code order and id order disagree.</summary>
    private readonly Guid[] _itemIds;

    public ConcurrencyLockOrderingTests()
    {
        var category = ItemCategory.Create("CAT1", "Category 1");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var warehouse = Warehouse.Create("WH1", "Warehouse One");
        var otherWarehouse = Warehouse.Create("WH2", "Warehouse Two");
        var supplier = Supplier.Create("SUP1", "Supplier One");

        var items = new[]
        {
            Item.Create("ITEM1", "Item One", category.Id, uom.Id),
            Item.Create("ITEM2", "Item Two", category.Id, uom.Id),
            Item.Create("ITEM3", "Item Three", category.Id, uom.Id)
        };

        _fixture.DbContext.ItemCategories.Add(category);
        _fixture.DbContext.UnitsOfMeasure.Add(uom);
        _fixture.DbContext.Items.AddRange(items);
        _fixture.DbContext.Warehouses.AddRange(warehouse, otherWarehouse);
        _fixture.DbContext.Suppliers.Add(supplier);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _warehouseId = warehouse.Id;
        _otherWarehouseId = otherWarehouse.Id;
        _supplierId = supplier.Id;
        _itemIds = [.. items.Select(i => i.Id)];
    }

    // ---- Goods receipt: the handler that walked client-submitted order ------------------------------

    [Fact]
    public async Task TwoReceiptsOfTheSameLines_SubmittedInOppositeOrders_AskForTheirLocksInOneOrder()
    {
        // THE assertion for this task. Both receipts cover the same three items in the same warehouse;
        // the only difference is the sequence the client listed them in. Before this task the handler
        // acquired one lock per line as the index loop reached it, so these two sequences were exact
        // reverses of each other -- the textbook deadlock, reachable by two users doing an ordinary
        // thing in a different order, with no load required.
        var (forwardOrderId, forwardLineIds) = await ApprovedPurchaseOrderAsync("PO-FWD", _itemIds);
        var (reverseOrderId, reverseLineIds) = await ApprovedPurchaseOrderAsync("PO-REV", _itemIds);

        var forward = new RecordingConcurrencyLock();
        var reverse = new RecordingConcurrencyLock();

        var forwardResult = await ReceiptHandlerWith(forward).Handle(
            new CreateGoodsReceiptCommand(forwardOrderId, "DN-FWD",
                [.. forwardLineIds.Select(id => new CreateGoodsReceiptLineInput(id, 5m))]),
            CancellationToken.None);

        _fixture.DbContext.ChangeTracker.Clear();

        var reverseResult = await ReceiptHandlerWith(reverse).Handle(
            new CreateGoodsReceiptCommand(reverseOrderId, "DN-REV",
                [.. reverseLineIds.Reverse().Select(id => new CreateGoodsReceiptLineInput(id, 5m))]),
            CancellationToken.None);

        // Both complete -- the acceptance's own wording.
        Assert.True(forwardResult.IsSuccess, forwardResult.IsFailure ? forwardResult.FirstError.Message : null);
        Assert.True(reverseResult.IsSuccess, reverseResult.IsFailure ? reverseResult.FirstError.Message : null);

        // And, the part that actually rules out the deadlock: they asked in the same sequence.
        Assert.Equal(3, forward.PairKeys.Count);
        Assert.Equal(forward.PairKeys, reverse.PairKeys);

        // Stated positively as well, so a future change that made both sequences equally wrong
        // (for example by sorting nothing and locking nothing) could not pass.
        Assert.Equal(
            forward.PairKeys.OrderBy(p => p.WarehouseId).ThenBy(p => p.ItemId),
            forward.PairKeys);
    }

    [Fact]
    public async Task AReceipt_StillPostsEachLineTheQuantityTheClientGaveIt()
    {
        // The locks moved out of the loop; the WORK did not. The loop still pairs request lines with
        // receipt lines by index, so hoisting the acquisition must not have shifted that pairing --
        // a silent off-by-one here would put one item's quantity onto another item's balance, which is
        // a far worse bug than the deadlock this task fixes.
        var (orderId, lineIds) = await ApprovedPurchaseOrderAsync("PO-QTY", _itemIds);

        var quantities = new[] { 1m, 2m, 3m };

        var result = await ReceiptHandlerWith(new RecordingConcurrencyLock()).Handle(
            new CreateGoodsReceiptCommand(orderId, "DN-QTY",
                [.. lineIds.Select((id, i) => new CreateGoodsReceiptLineInput(id, quantities[i]))]),
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);

        var balances = new GetStockBalanceQueryHandler(_fixture.DbContext);

        for (var i = 0; i < _itemIds.Length; i++)
        {
            var balance = await balances.Handle(
                new GetStockBalanceQuery(_itemIds[i], _warehouseId), CancellationToken.None);

            Assert.Equal(quantities[i], balance.Value.QuantityOnHand);
        }
    }

    [Fact]
    public async Task OneItemOnTwoLinesOfTheSameOrder_IsLockedOnce()
    {
        // A purchase order may list one item twice (two prices, two expected lots). Re-acquiring an
        // advisory lock already held in the same transaction is harmless, so the old per-line code was
        // not WRONG here -- it was a round trip for nothing, once per repeat. Collapsing duplicates is
        // part of the shared protocol, and this is the only place the collapse is observable.
        var (orderId, lineIds) = await ApprovedPurchaseOrderAsync(
            "PO-DUP", [_itemIds[0], _itemIds[0], _itemIds[1]]);

        var recorder = new RecordingConcurrencyLock();

        var result = await ReceiptHandlerWith(recorder).Handle(
            new CreateGoodsReceiptCommand(orderId, "DN-DUP",
                [.. lineIds.Select(id => new CreateGoodsReceiptLineInput(id, 4m))]),
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);

        Assert.Equal(3, lineIds.Count);
        Assert.Equal(2, recorder.PairKeys.Count);
        Assert.Equal(recorder.PairKeys.Distinct(), recorder.PairKeys);
    }

    [Fact]
    public async Task VoidingTwoReceiptsBuiltInOppositeOrders_AsksForTheLocksInOneOrder()
    {
        // The void path needed the same protocol, and for a DIFFERENT reason than the create path --
        // which I only learned by running this test against a deliberately unsorted build of the shared
        // helper, where it passed.
        //
        // The void loops over `goodsReceipt.Lines` loaded by an `Include` with **no `OrderBy`**. So its
        // sequence is not the submitting client's order, as I had assumed: it is whatever order the
        // provider returns. A probe confirmed it is neither -- lines submitted 3rd, 2nd, 1st came back
        // 3rd, 1st, 2nd. That is worse than a client order rather than better: a client order is at least
        // something you can reason about, while an unordered read can change with the provider, the EF
        // version, or the query plan, and nothing in the code says it may not.
        //
        // So varying the submission order, which is what this test does, cannot demonstrate the old
        // defect here. What it can assert -- and what does fail on an unsorted helper -- is that the
        // sequence the void asks for is the fixed one, whatever order the read happened to hand it.
        var forwardReceiptId = await PostedReceiptAsync("PO-VF", _itemIds, reverseSubmission: false);
        var reverseReceiptId = await PostedReceiptAsync("PO-VR", _itemIds, reverseSubmission: true);

        var forward = new RecordingConcurrencyLock();
        var reverse = new RecordingConcurrencyLock();

        var forwardResult = await new VoidGoodsReceiptCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, forward)
            .Handle(new VoidGoodsReceiptCommand(forwardReceiptId), CancellationToken.None);

        _fixture.DbContext.ChangeTracker.Clear();

        var reverseResult = await new VoidGoodsReceiptCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, reverse)
            .Handle(new VoidGoodsReceiptCommand(reverseReceiptId), CancellationToken.None);

        Assert.True(forwardResult.IsSuccess, forwardResult.IsFailure ? forwardResult.FirstError.Message : null);
        Assert.True(reverseResult.IsSuccess, reverseResult.IsFailure ? reverseResult.FirstError.Message : null);

        Assert.Equal(3, forward.PairKeys.Count);
        Assert.Equal(forward.PairKeys, reverse.PairKeys);

        Assert.Equal(forward.PairKeys.OrderBy(p => p.WarehouseId).ThenBy(p => p.ItemId), forward.PairKeys);
        Assert.Equal(reverse.PairKeys.OrderBy(p => p.WarehouseId).ThenBy(p => p.ItemId), reverse.PairKeys);
    }

    // ---- The two handlers that were already right, now on the shared protocol -----------------------

    [Fact]
    public async Task AWarehouseTransfer_OrdersItsLocksTheSameWayAReceiptDoes()
    {
        // The transfer handlers wrote this protocol out by hand and were right; the receipt handlers
        // did not have it at all. Extracting it rather than copying it a fourth time only pays off if
        // the extracted version really is the transfer handler's behaviour -- so this asserts the two
        // families agree on one sequence, which is the property a single implementation guarantees and
        // four hand-written ones only promise.
        var (orderId, lineIds) = await ApprovedPurchaseOrderAsync("PO-XFER", _itemIds);

        var receiptLock = new RecordingConcurrencyLock();

        var seeded = await ReceiptHandlerWith(receiptLock).Handle(
            new CreateGoodsReceiptCommand(orderId, "DN-XFER",
                [.. lineIds.Select(id => new CreateGoodsReceiptLineInput(id, 9m))]),
            CancellationToken.None);

        Assert.True(seeded.IsSuccess, seeded.IsFailure ? seeded.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var transferLock = new RecordingConcurrencyLock();

        var transfer = await new CreateWarehouseTransferCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, transferLock, _fixture.DocumentNumberGenerator)
            .Handle(
                new CreateWarehouseTransferCommand(_warehouseId, _otherWarehouseId, "REF-1",
                    [.. _itemIds.Reverse().Select(id => new CreateWarehouseTransferLineInput(id, 2m))]),
                CancellationToken.None);

        Assert.True(transfer.IsSuccess, transfer.IsFailure ? transfer.FirstError.Message : null);

        // Six pairs: three items across two warehouses, source and destination.
        Assert.Equal(6, transferLock.PairKeys.Count);

        // The source-warehouse subsequence is exactly what the receipt asked for, in the same order,
        // although the transfer's items were submitted reversed and its pairs span two warehouses.
        Assert.Equal(
            receiptLock.PairKeys,
            transferLock.PairKeys.Where(p => p.WarehouseId == _warehouseId).ToList());

        Assert.Equal(
            transferLock.PairKeys.OrderBy(p => p.WarehouseId).ThenBy(p => p.ItemId),
            transferLock.PairKeys);
    }

    // ---- Helpers -----------------------------------------------------------------------------------

    private CreateGoodsReceiptCommandHandler ReceiptHandlerWith(IInventoryConcurrencyLock concurrencyLock) =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _dateTimeProvider, concurrencyLock,
            _fixture.DocumentNumberGenerator, new FakeCurrentUserService());

    private async Task<(Guid OrderId, IReadOnlyList<Guid> LineIds)> ApprovedPurchaseOrderAsync(
        string number, IReadOnlyList<Guid> itemIds)
    {
        var po = PurchaseOrder.Create(number, _supplierId, _warehouseId);

        foreach (var itemId in itemIds)
            po.AddLine(itemId, 10m);

        po.Submit();
        po.Approve(Guid.NewGuid(), DateTimeOffset.UtcNow);

        _fixture.DbContext.PurchaseOrders.Add(po);
        await _fixture.DbContext.SaveChangesAsync(CancellationToken.None);

        var lineIds = po.Lines.Select(l => l.Id).ToList();

        _fixture.DbContext.ChangeTracker.Clear();

        return (po.Id, lineIds);
    }

    private async Task<Guid> PostedReceiptAsync(
        string number, IReadOnlyList<Guid> itemIds, bool reverseSubmission)
    {
        var (orderId, lineIds) = await ApprovedPurchaseOrderAsync(number, itemIds);

        var submitted = reverseSubmission ? lineIds.Reverse().ToList() : lineIds;

        var result = await ReceiptHandlerWith(new NoOpInventoryConcurrencyLock()).Handle(
            new CreateGoodsReceiptCommand(orderId, "DN-" + number,
                [.. submitted.Select(id => new CreateGoodsReceiptLineInput(id, 6m))]),
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);

        _fixture.DbContext.ChangeTracker.Clear();

        return result.Value;
    }

    /// <summary>
    /// Records the sequence of pairs a handler asked to lock. The order of this list <em>is</em> the
    /// thing under test -- a double that only counted calls would pass on the broken code.
    /// </summary>
    private sealed class RecordingConcurrencyLock : IInventoryConcurrencyLock
    {
        public List<(Guid ItemId, Guid WarehouseId)> PairKeys { get; } = [];

        public List<Guid> RecordKeys { get; } = [];

        public Task AcquireAsync(Guid itemId, Guid warehouseId, CancellationToken cancellationToken = default)
        {
            PairKeys.Add((itemId, warehouseId));
            return Task.CompletedTask;
        }

        public Task AcquireAsync(Guid recordId, CancellationToken cancellationToken = default)
        {
            RecordKeys.Add(recordId);
            return Task.CompletedTask;
        }
    }

    public void Dispose() => _fixture.Dispose();
}
