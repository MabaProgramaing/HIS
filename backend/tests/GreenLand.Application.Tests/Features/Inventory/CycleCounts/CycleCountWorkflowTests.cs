using GreenLand.Application.Features.Inventory.CycleCounts.Commands.CancelCycleCount;
using GreenLand.Application.Features.Inventory.CycleCounts.Commands.CompleteCycleCount;
using GreenLand.Application.Features.Inventory.CycleCounts.Commands.CreateCycleCount;
using GreenLand.Application.Features.Inventory.CycleCounts.Commands.RecordCycleCountLines;
using GreenLand.Application.Features.Inventory.CycleCounts.Commands.StartCycleCount;
using GreenLand.Application.Features.Inventory.Ledger.Commands.PostInventoryTransaction;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Inventory.CycleCounts;

public class CycleCountWorkflowTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _itemAId;
    private readonly Guid _itemBId;
    private readonly Guid _itemCId;
    private readonly Guid _warehouseId;
    private readonly Guid _otherWarehouseId;

    public CycleCountWorkflowTests()
    {
        var category = ItemCategory.Create("CAT1", "Category 1");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var itemA = Item.Create("ITEMA", "Item A", category.Id, uom.Id);
        var itemB = Item.Create("ITEMB", "Item B", category.Id, uom.Id);
        var itemC = Item.Create("ITEMC", "Item C", category.Id, uom.Id);
        var warehouse = Warehouse.Create("WH-MAIN", "Main Warehouse");
        var otherWarehouse = Warehouse.Create("WH-OTHER", "Other Warehouse");

        _fixture.DbContext.ItemCategories.Add(category);
        _fixture.DbContext.UnitsOfMeasure.Add(uom);
        _fixture.DbContext.Items.AddRange(itemA, itemB, itemC);
        _fixture.DbContext.Warehouses.AddRange(warehouse, otherWarehouse);
        _fixture.DbContext.SaveChanges();

        _itemAId = itemA.Id;
        _itemBId = itemB.Id;
        _itemCId = itemC.Id;
        _warehouseId = warehouse.Id;
        _otherWarehouseId = otherWarehouse.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private CreateCycleCountCommandHandler CreateCreateHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _fixture.DocumentNumberGenerator);

    private StartCycleCountCommandHandler CreateStartHandler() => new(_fixture.DbContext, _fixture.UnitOfWork);

    private RecordCycleCountLinesCommandHandler CreateRecordHandler() => new(_fixture.DbContext, _fixture.UnitOfWork);

    private CompleteCycleCountCommandHandler CreateCompleteHandler() =>
        new(_fixture.DbContext, _fixture.UnitOfWork, _fixture.ConcurrencyLock);

    private CancelCycleCountCommandHandler CreateCancelHandler() => new(_fixture.DbContext, _fixture.UnitOfWork);

    private async Task PostOpeningBalanceAsync(Guid itemId, Guid warehouseId, decimal quantity)
    {
        var handler = new PostInventoryTransactionCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _fixture.ConcurrencyLock, new FakeCurrentUserService(), new FakeDateTimeProvider());

        var result = await handler.Handle(
            new PostInventoryTransactionCommand(InventoryTransactionType.OpeningBalance, itemId, warehouseId, quantity, null, null, null),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task Create_SnapshotsExpectedQuantityFromCurrentLedgerBalance()
    {
        await PostOpeningBalanceAsync(_itemAId, _warehouseId, 20m);

        var result = await CreateCreateHandler().Handle(
            new CreateCycleCountCommand(_warehouseId, DateOnly.FromDateTime(DateTime.UtcNow), null, [_itemAId]), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var cycleCount = await _fixture.DbContext.CycleCounts.Include(c => c.Lines).FirstAsync(c => c.Id == result.Value);

        Assert.Equal(CycleCountStatus.Planned, cycleCount.Status);
        Assert.Single(cycleCount.Lines);
        Assert.Equal(20m, cycleCount.Lines.First().ExpectedQuantity);
        Assert.Null(cycleCount.Lines.First().CountedQuantity);
    }

    [Fact]
    public async Task Create_NoItemIds_DefaultsToAllItemsWithNonZeroBalance()
    {
        await PostOpeningBalanceAsync(_itemAId, _warehouseId, 20m);
        await PostOpeningBalanceAsync(_itemBId, _warehouseId, 5m);
        // itemC has no transactions -- zero balance, excluded from the default.

        var result = await CreateCreateHandler().Handle(
            new CreateCycleCountCommand(_warehouseId, DateOnly.FromDateTime(DateTime.UtcNow), null, null), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var cycleCount = await _fixture.DbContext.CycleCounts.Include(c => c.Lines).FirstAsync(c => c.Id == result.Value);

        Assert.Equal(2, cycleCount.Lines.Count);
        Assert.Contains(cycleCount.Lines, l => l.ItemId == _itemAId && l.ExpectedQuantity == 20m);
        Assert.Contains(cycleCount.Lines, l => l.ItemId == _itemBId && l.ExpectedQuantity == 5m);
    }

    [Fact]
    public async Task Create_NoItemIdsAndNoBalances_FailsValidation()
    {
        var result = await CreateCreateHandler().Handle(
            new CreateCycleCountCommand(_warehouseId, DateOnly.FromDateTime(DateTime.UtcNow), null, null), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("CycleCount.NoItemsToCount", result.FirstError.Code);
    }

    [Fact]
    public async Task Create_NonExistentWarehouse_FailsValidation()
    {
        var result = await CreateCreateHandler().Handle(
            new CreateCycleCountCommand(Guid.NewGuid(), DateOnly.FromDateTime(DateTime.UtcNow), null, [_itemAId]), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("CycleCount.InvalidWarehouse", result.FirstError.Code);
    }

    [Fact]
    public async Task Create_NonExistentItem_FailsValidation()
    {
        var result = await CreateCreateHandler().Handle(
            new CreateCycleCountCommand(_warehouseId, DateOnly.FromDateTime(DateTime.UtcNow), null, [Guid.NewGuid()]), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("CycleCount.InvalidItem", result.FirstError.Code);
    }

    [Fact]
    public async Task FullWorkflow_CreateStartRecordComplete_GeneratesAdjustmentsOnlyForVarianceLines()
    {
        await PostOpeningBalanceAsync(_itemAId, _warehouseId, 20m); // will be counted higher -> positive adjustment
        await PostOpeningBalanceAsync(_itemBId, _warehouseId, 10m); // will be counted lower -> negative adjustment
        await PostOpeningBalanceAsync(_itemCId, _warehouseId, 5m);  // will be counted the same -> no adjustment

        var createResult = await CreateCreateHandler().Handle(
            new CreateCycleCountCommand(_warehouseId, DateOnly.FromDateTime(DateTime.UtcNow), "Routine count", [_itemAId, _itemBId, _itemCId]),
            CancellationToken.None);
        Assert.True(createResult.IsSuccess);
        var cycleCountId = createResult.Value;

        var startResult = await CreateStartHandler().Handle(new StartCycleCountCommand(cycleCountId), CancellationToken.None);
        Assert.True(startResult.IsSuccess);

        var cycleCount = await _fixture.DbContext.CycleCounts.Include(c => c.Lines).FirstAsync(c => c.Id == cycleCountId);
        Assert.Equal(CycleCountStatus.InProgress, cycleCount.Status);

        var lineA = cycleCount.Lines.First(l => l.ItemId == _itemAId);
        var lineB = cycleCount.Lines.First(l => l.ItemId == _itemBId);
        var lineC = cycleCount.Lines.First(l => l.ItemId == _itemCId);

        var recordResult = await CreateRecordHandler().Handle(
            new RecordCycleCountLinesCommand(cycleCountId,
            [
                new RecordCycleCountLineInput(lineA.Id, 25m),
                new RecordCycleCountLineInput(lineB.Id, 7m),
                new RecordCycleCountLineInput(lineC.Id, 5m)
            ]), CancellationToken.None);
        Assert.True(recordResult.IsSuccess);

        var completeResult = await CreateCompleteHandler().Handle(new CompleteCycleCountCommand(cycleCountId), CancellationToken.None);
        Assert.True(completeResult.IsSuccess);

        var completed = await _fixture.DbContext.CycleCounts.FirstAsync(c => c.Id == cycleCountId);
        Assert.Equal(CycleCountStatus.Completed, completed.Status);

        var adjustments = await _fixture.DbContext.InventoryTransactions
            .Where(t => t.ReferenceNumber == cycleCount.Number)
            .ToListAsync();

        Assert.Equal(2, adjustments.Count);

        var positiveAdjustment = Assert.Single(adjustments, t => t.Type == InventoryTransactionType.PositiveAdjustment);
        Assert.Equal(_itemAId, positiveAdjustment.ItemId);
        Assert.Equal(5m, positiveAdjustment.Quantity);
        Assert.Equal("CycleCount", positiveAdjustment.ReasonCode);

        var negativeAdjustment = Assert.Single(adjustments, t => t.Type == InventoryTransactionType.NegativeAdjustment);
        Assert.Equal(_itemBId, negativeAdjustment.ItemId);
        Assert.Equal(3m, negativeAdjustment.Quantity);

        Assert.DoesNotContain(adjustments, t => t.ItemId == _itemCId);
    }

    [Fact]
    public async Task Complete_WithUncountedLine_FailsValidation()
    {
        await PostOpeningBalanceAsync(_itemAId, _warehouseId, 20m);
        await PostOpeningBalanceAsync(_itemBId, _warehouseId, 10m);

        var createResult = await CreateCreateHandler().Handle(
            new CreateCycleCountCommand(_warehouseId, DateOnly.FromDateTime(DateTime.UtcNow), null, [_itemAId, _itemBId]), CancellationToken.None);
        var cycleCountId = createResult.Value;

        await CreateStartHandler().Handle(new StartCycleCountCommand(cycleCountId), CancellationToken.None);

        var cycleCount = await _fixture.DbContext.CycleCounts.Include(c => c.Lines).FirstAsync(c => c.Id == cycleCountId);
        var lineA = cycleCount.Lines.First(l => l.ItemId == _itemAId);

        await CreateRecordHandler().Handle(
            new RecordCycleCountLinesCommand(cycleCountId, [new RecordCycleCountLineInput(lineA.Id, 20m)]), CancellationToken.None);

        var completeResult = await CreateCompleteHandler().Handle(new CompleteCycleCountCommand(cycleCountId), CancellationToken.None);

        Assert.True(completeResult.IsFailure);
        Assert.Equal("CycleCount.InvalidTransition", completeResult.FirstError.Code);

        var stillInProgress = await _fixture.DbContext.CycleCounts.FirstAsync(c => c.Id == cycleCountId);
        Assert.Equal(CycleCountStatus.InProgress, stillInProgress.Status);

        Assert.False(await _fixture.DbContext.InventoryTransactions.AnyAsync(t => t.ReferenceNumber == cycleCount.Number));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Cancel_FromPlannedOrInProgress_Succeeds(bool startFirst)
    {
        await PostOpeningBalanceAsync(_itemAId, _warehouseId, 20m);

        var createResult = await CreateCreateHandler().Handle(
            new CreateCycleCountCommand(_warehouseId, DateOnly.FromDateTime(DateTime.UtcNow), null, [_itemAId]), CancellationToken.None);
        var cycleCountId = createResult.Value;

        if (startFirst)
            await CreateStartHandler().Handle(new StartCycleCountCommand(cycleCountId), CancellationToken.None);

        var cancelResult = await CreateCancelHandler().Handle(new CancelCycleCountCommand(cycleCountId), CancellationToken.None);

        Assert.True(cancelResult.IsSuccess);

        var cancelled = await _fixture.DbContext.CycleCounts.FirstAsync(c => c.Id == cycleCountId);
        Assert.Equal(CycleCountStatus.Cancelled, cancelled.Status);

        Assert.False(await _fixture.DbContext.InventoryTransactions.AnyAsync(t =>
            t.Type == InventoryTransactionType.PositiveAdjustment || t.Type == InventoryTransactionType.NegativeAdjustment));
    }

    [Fact]
    public async Task Cancel_AfterCompleted_FailsConflict()
    {
        await PostOpeningBalanceAsync(_itemAId, _warehouseId, 20m);

        var createResult = await CreateCreateHandler().Handle(
            new CreateCycleCountCommand(_warehouseId, DateOnly.FromDateTime(DateTime.UtcNow), null, [_itemAId]), CancellationToken.None);
        var cycleCountId = createResult.Value;

        await CreateStartHandler().Handle(new StartCycleCountCommand(cycleCountId), CancellationToken.None);

        var cycleCount = await _fixture.DbContext.CycleCounts.Include(c => c.Lines).FirstAsync(c => c.Id == cycleCountId);
        var lineA = cycleCount.Lines.First();

        await CreateRecordHandler().Handle(
            new RecordCycleCountLinesCommand(cycleCountId, [new RecordCycleCountLineInput(lineA.Id, 20m)]), CancellationToken.None);
        await CreateCompleteHandler().Handle(new CompleteCycleCountCommand(cycleCountId), CancellationToken.None);

        var cancelResult = await CreateCancelHandler().Handle(new CancelCycleCountCommand(cycleCountId), CancellationToken.None);

        Assert.True(cancelResult.IsFailure);
        Assert.Equal("CycleCount.InvalidTransition", cancelResult.FirstError.Code);
    }

    [Fact]
    public async Task RecordLines_UnknownLineId_FailsValidation()
    {
        await PostOpeningBalanceAsync(_itemAId, _warehouseId, 20m);

        var createResult = await CreateCreateHandler().Handle(
            new CreateCycleCountCommand(_warehouseId, DateOnly.FromDateTime(DateTime.UtcNow), null, [_itemAId]), CancellationToken.None);
        var cycleCountId = createResult.Value;

        await CreateStartHandler().Handle(new StartCycleCountCommand(cycleCountId), CancellationToken.None);

        var recordResult = await CreateRecordHandler().Handle(
            new RecordCycleCountLinesCommand(cycleCountId, [new RecordCycleCountLineInput(Guid.NewGuid(), 20m)]), CancellationToken.None);

        Assert.True(recordResult.IsFailure);
        Assert.Equal("CycleCount.InvalidLine", recordResult.FirstError.Code);
    }

    [Fact]
    public async Task RecordLines_WhilePlanned_FailsConflict()
    {
        await PostOpeningBalanceAsync(_itemAId, _warehouseId, 20m);

        var createResult = await CreateCreateHandler().Handle(
            new CreateCycleCountCommand(_warehouseId, DateOnly.FromDateTime(DateTime.UtcNow), null, [_itemAId]), CancellationToken.None);
        var cycleCountId = createResult.Value;

        var cycleCount = await _fixture.DbContext.CycleCounts.Include(c => c.Lines).FirstAsync(c => c.Id == cycleCountId);
        var lineA = cycleCount.Lines.First();

        var recordResult = await CreateRecordHandler().Handle(
            new RecordCycleCountLinesCommand(cycleCountId, [new RecordCycleCountLineInput(lineA.Id, 20m)]), CancellationToken.None);

        Assert.True(recordResult.IsFailure);
        Assert.Equal("CycleCount.InvalidTransition", recordResult.FirstError.Code);
    }

    [Fact]
    public async Task Start_Resnapshot_UpdatesExpectedQuantityFromCurrentLedgerBalance()
    {
        await PostOpeningBalanceAsync(_itemAId, _warehouseId, 20m);

        var createResult = await CreateCreateHandler().Handle(
            new CreateCycleCountCommand(_warehouseId, DateOnly.FromDateTime(DateTime.UtcNow), null, [_itemAId]), CancellationToken.None);
        var cycleCountId = createResult.Value;

        // Stock moves after the count was created but before it's started.
        await PostOpeningBalanceAsync(_itemAId, _warehouseId, 5m);

        var startResult = await CreateStartHandler().Handle(new StartCycleCountCommand(cycleCountId, true), CancellationToken.None);
        Assert.True(startResult.IsSuccess);

        var cycleCount = await _fixture.DbContext.CycleCounts.Include(c => c.Lines).FirstAsync(c => c.Id == cycleCountId);
        Assert.Equal(25m, cycleCount.Lines.First().ExpectedQuantity);
    }

    [Fact]
    public async Task Create_ExplicitItemIds_IsolatedPerWarehouse()
    {
        await PostOpeningBalanceAsync(_itemAId, _warehouseId, 20m);
        await PostOpeningBalanceAsync(_itemAId, _otherWarehouseId, 999m);

        var result = await CreateCreateHandler().Handle(
            new CreateCycleCountCommand(_warehouseId, DateOnly.FromDateTime(DateTime.UtcNow), null, [_itemAId]), CancellationToken.None);

        var cycleCount = await _fixture.DbContext.CycleCounts.Include(c => c.Lines).FirstAsync(c => c.Id == result.Value);

        Assert.Equal(20m, cycleCount.Lines.First().ExpectedQuantity);
    }

    public void Dispose() => _fixture.Dispose();
}
