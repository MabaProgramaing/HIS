using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Inventory.Replenishment;
using GreenLand.Application.Features.Inventory.Reports.Queries.GetWarehouseShortages;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Inventory.Replenishment;

/// <summary>
/// Covers the two things par levels and kanban are for (spec §23): a ward and the main store needing
/// different levels for the same item, and a replenishment signal that works where nobody is reading
/// stock reports.
/// </summary>
public class ReplenishmentTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeDateTimeProvider _clock = new();

    private readonly Guid _itemId;
    private readonly Guid _mainWarehouseId;
    private readonly Guid _wardWarehouseId;

    public ReplenishmentTests()
    {
        var category = ItemCategory.Create("CAT1", "Category 1");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var item = Item.Create("ITEM1", "Item One", category.Id, uom.Id, minQuantity: 100m);
        var main = Warehouse.Create("MAIN", "Main Store");
        var ward = Warehouse.Create("WARD", "Ward Trolley");

        _fixture.DbContext.ItemCategories.Add(category);
        _fixture.DbContext.UnitsOfMeasure.Add(uom);
        _fixture.DbContext.Items.Add(item);
        _fixture.DbContext.Warehouses.AddRange(main, ward);
        _fixture.DbContext.SaveChanges();

        _itemId = item.Id;
        _mainWarehouseId = main.Id;
        _wardWarehouseId = ward.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private CreateStockParLevelCommandHandler CreateParHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext);

    private UpdateStockParLevelCommandHandler UpdateParHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _clock);

    private CreateKanbanBinCommandHandler CreateBinHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext);

    private EmptyKanbanBinCommandHandler EmptyBinHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _clock, new FakeCurrentUserService { UserId = Guid.NewGuid() });

    private MarkKanbanBinReplenishingCommandHandler ReplenishingHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _clock);

    private RefillKanbanBinCommandHandler RefillHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _clock);

    private async Task StockAsync(Guid warehouseId, decimal quantity)
    {
        var receipt = InventoryTransaction.Create(
            InventoryTransactionType.Receipt, _itemId, warehouseId, quantity, stockStatus: StockStatus.Available);

        await _fixture.UnitOfWork.Repository<InventoryTransaction>().AddAsync(receipt, CancellationToken.None);
        await StockBalanceProjector.ApplyAsync(_fixture.DbContext, receipt, CancellationToken.None);
        await _fixture.UnitOfWork.SaveChangesAsync(CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private async Task<Guid> ParLevelAsync(
        Guid warehouseId,
        decimal reorderPoint,
        decimal parQuantity,
        ReplenishmentMethod method = ReplenishmentMethod.ParLevel)
    {
        var result = await CreateParHandler().Handle(
            new CreateStockParLevelCommand(_itemId, warehouseId, reorderPoint, parQuantity, method),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();
        return result.Value;
    }

    [Fact]
    public async Task ParLevel_RefusesAParBelowItsOwnReorderPoint()
    {
        // Replenishing to a level under the reorder point never restores the buffer.
        var result = await CreateParHandler().Handle(
            new CreateStockParLevelCommand(_itemId, _wardWarehouseId, ReorderPoint: 10m, ParQuantity: 8m),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("ParLevel.Invalid", result.FirstError.Code);
    }

    [Fact]
    public async Task ParLevel_RefusesASecondLevelForTheSamePlace()
    {
        await ParLevelAsync(_wardWarehouseId, 10m, 30m);

        var result = await CreateParHandler().Handle(
            new CreateStockParLevelCommand(_itemId, _wardWarehouseId, 5m, 20m), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("ParLevel.Duplicate", result.FirstError.Code);
    }

    [Fact]
    public async Task ParLevel_ReportsOnHandAndTheTopUpQuantity()
    {
        await ParLevelAsync(_wardWarehouseId, 10m, 30m);
        await StockAsync(_wardWarehouseId, 8m);

        var result = await new ListStockParLevelsQueryHandler(_fixture.DbContext)
            .Handle(new ListStockParLevelsQuery(WarehouseId: _wardWarehouseId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var row = Assert.Single(result.Value);
        Assert.Equal(8m, row.QuantityOnHand);
        Assert.True(row.IsBreached);
        Assert.Equal(22m, row.SuggestedQuantity);
    }

    [Fact]
    public async Task ParLevel_CountsOnlyAvailableStockAsCover()
    {
        await ParLevelAsync(_wardWarehouseId, 10m, 30m);
        await StockAsync(_wardWarehouseId, 8m);

        // 20 more arrive but sit in quarantine: physically present, not issuable.
        var quarantined = InventoryTransaction.Create(
            InventoryTransactionType.Receipt, _itemId, _wardWarehouseId, 20m, stockStatus: StockStatus.Quarantine);
        await _fixture.UnitOfWork.Repository<InventoryTransaction>().AddAsync(quarantined, CancellationToken.None);
        await StockBalanceProjector.ApplyAsync(_fixture.DbContext, quarantined, CancellationToken.None);
        await _fixture.UnitOfWork.SaveChangesAsync(CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await new ListStockParLevelsQueryHandler(_fixture.DbContext)
            .Handle(new ListStockParLevelsQuery(WarehouseId: _wardWarehouseId), CancellationToken.None);

        var row = Assert.Single(result.Value);
        Assert.Equal(8m, row.QuantityOnHand);
        Assert.True(row.IsBreached);
    }

    [Fact]
    public async Task BreachedOnly_HidesLevelsThatAreStillCovered()
    {
        await ParLevelAsync(_wardWarehouseId, 10m, 30m);
        await StockAsync(_wardWarehouseId, 25m);

        var result = await new ListStockParLevelsQueryHandler(_fixture.DbContext)
            .Handle(new ListStockParLevelsQuery(BreachedOnly: true), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value);
    }

    [Fact]
    public async Task Update_RecordsTheChangeAsAReview()
    {
        var id = await ParLevelAsync(_wardWarehouseId, 10m, 30m);

        Assert.True((await UpdateParHandler().Handle(
            new UpdateStockParLevelCommand(id, 12m, 40m, SafetyStock: 5m, Notes: "Usage up since the new ward opened."),
            CancellationToken.None)).IsSuccess);

        var parLevel = await _fixture.DbContext.StockParLevels.AsNoTracking().SingleAsync(p => p.Id == id);
        Assert.Equal(12m, parLevel.ReorderPoint);
        Assert.Equal(40m, parLevel.ParQuantity);
        Assert.Equal(5m, parLevel.SafetyStock);
        Assert.NotNull(parLevel.LastReviewedAt);
    }

    [Fact]
    public async Task ShortageReport_UsesTheWarehousesOwnParLevelOverTheItemMinimum()
    {
        // The item's global minimum is 100. The ward keeps 12 and holds 20 -- comfortably stocked for
        // a ward, but "short" if the global figure were applied to it.
        await ParLevelAsync(_wardWarehouseId, 12m, 40m);
        await StockAsync(_wardWarehouseId, 20m);

        var result = await new GetWarehouseShortagesQueryHandler(_fixture.DbContext)
            .Handle(new GetWarehouseShortagesQuery(_wardWarehouseId, null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.DoesNotContain(result.Value.Lines, l => l.WarehouseId == _wardWarehouseId);
    }

    [Fact]
    public async Task ShortageReport_FallsBackToTheItemMinimumWhereNoParLevelIsSet()
    {
        // No par level for the main store, so the item's global minimum of 100 applies.
        await StockAsync(_mainWarehouseId, 20m);

        var result = await new GetWarehouseShortagesQueryHandler(_fixture.DbContext)
            .Handle(new GetWarehouseShortagesQuery(_mainWarehouseId, null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Contains(result.Value.Lines, l => l.WarehouseId == _mainWarehouseId);
    }

    [Fact]
    public async Task ShortageReport_StillFlagsAWardThatIsBelowItsOwnLevel()
    {
        await ParLevelAsync(_wardWarehouseId, 12m, 40m);
        await StockAsync(_wardWarehouseId, 5m);

        var result = await new GetWarehouseShortagesQueryHandler(_fixture.DbContext)
            .Handle(new GetWarehouseShortagesQuery(_wardWarehouseId, null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Contains(result.Value.Lines, l => l.WarehouseId == _wardWarehouseId);
    }

    [Fact]
    public async Task Kanban_RefusesBinsOnAParLevelLocation()
    {
        // Bins on a par-level location would never be looked at.
        var id = await ParLevelAsync(_wardWarehouseId, 10m, 30m, ReplenishmentMethod.ParLevel);

        var result = await CreateBinHandler().Handle(
            new CreateKanbanBinCommand(id, "BIN-A", 15m), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Kanban.NotKanban", result.FirstError.Code);
    }

    [Fact]
    public async Task Kanban_RefusesADuplicateBinCodeInTheSameWarehouse()
    {
        var id = await ParLevelAsync(_wardWarehouseId, 10m, 30m, ReplenishmentMethod.TwoBinKanban);
        Assert.True((await CreateBinHandler().Handle(new CreateKanbanBinCommand(id, "BIN-A", 15m), CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateBinHandler().Handle(new CreateKanbanBinCommand(id, "BIN-A", 15m), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Kanban.DuplicateBin", result.FirstError.Code);
    }

    [Fact]
    public async Task Kanban_RunsEmptyThenReplenishingThenBackIntoUse()
    {
        var parId = await ParLevelAsync(_wardWarehouseId, 10m, 30m, ReplenishmentMethod.TwoBinKanban);
        var created = await CreateBinHandler().Handle(new CreateKanbanBinCommand(parId, "BIN-A", 15m), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.True((await EmptyBinHandler().Handle(new EmptyKanbanBinCommand(created.Value), CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var emptied = await _fixture.DbContext.KanbanBins.AsNoTracking().SingleAsync(b => b.Id == created.Value);
        Assert.Equal(KanbanBinState.Empty, emptied.State);
        Assert.NotNull(emptied.EmptiedAt);
        Assert.NotNull(emptied.EmptiedByUserId);

        var requisitionId = Guid.NewGuid();
        Assert.True((await ReplenishingHandler().Handle(
            new MarkKanbanBinReplenishingCommand(created.Value, requisitionId), CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var replenishing = await _fixture.DbContext.KanbanBins.AsNoTracking().SingleAsync(b => b.Id == created.Value);
        Assert.Equal(KanbanBinState.Replenishing, replenishing.State);
        Assert.Equal(requisitionId, replenishing.ReplenishmentRequisitionId);

        Assert.True((await RefillHandler().Handle(new RefillKanbanBinCommand(created.Value), CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var refilled = await _fixture.DbContext.KanbanBins.AsNoTracking().SingleAsync(b => b.Id == created.Value);
        Assert.Equal(KanbanBinState.InUse, refilled.State);
        Assert.NotNull(refilled.LastRefilledAt);

        // The signal fields are cleared, otherwise the bin looks overdue forever.
        Assert.Null(refilled.EmptiedAt);
        Assert.Null(refilled.ReplenishmentRequisitionId);
    }

    [Fact]
    public async Task Kanban_RefusesToEmptyABinThatIsAlreadyEmpty()
    {
        var parId = await ParLevelAsync(_wardWarehouseId, 10m, 30m, ReplenishmentMethod.TwoBinKanban);
        var created = await CreateBinHandler().Handle(new CreateKanbanBinCommand(parId, "BIN-A", 15m), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        await EmptyBinHandler().Handle(new EmptyKanbanBinCommand(created.Value), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await EmptyBinHandler().Handle(new EmptyKanbanBinCommand(created.Value), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Kanban.CannotEmpty", result.FirstError.Code);
    }

    [Fact]
    public async Task Kanban_RefusesToRefillABinNobodyFlaggedEmpty()
    {
        var parId = await ParLevelAsync(_wardWarehouseId, 10m, 30m, ReplenishmentMethod.TwoBinKanban);
        var created = await CreateBinHandler().Handle(new CreateKanbanBinCommand(parId, "BIN-A", 15m), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await RefillHandler().Handle(new RefillKanbanBinCommand(created.Value), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Kanban.CannotRefill", result.FirstError.Code);
    }

    [Fact]
    public async Task Kanban_ListsBinsNeedingActionFirst()
    {
        var parId = await ParLevelAsync(_wardWarehouseId, 10m, 30m, ReplenishmentMethod.TwoBinKanban);

        var binA = await CreateBinHandler().Handle(new CreateKanbanBinCommand(parId, "BIN-A", 15m), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();
        var binB = await CreateBinHandler().Handle(new CreateKanbanBinCommand(parId, "BIN-B", 15m), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        // B empties; A stays in use.
        await EmptyBinHandler().Handle(new EmptyKanbanBinCommand(binB.Value), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await new ListKanbanBinsQueryHandler(_fixture.DbContext)
            .Handle(new ListKanbanBinsQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(binB.Value, result.Value[0].Id);
        Assert.Equal(binA.Value, result.Value[1].Id);
    }

    [Fact]
    public async Task Deactivate_FallsTheWarehouseBackToTheItemMinimum()
    {
        var id = await ParLevelAsync(_wardWarehouseId, 12m, 40m);
        await StockAsync(_wardWarehouseId, 20m);

        Assert.True((await new DeactivateStockParLevelCommandHandler(_fixture.UnitOfWork, _fixture.DbContext)
            .Handle(new DeactivateStockParLevelCommand(id), CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        // With the ward's own level switched off, the item's global minimum of 100 applies again.
        var result = await new GetWarehouseShortagesQueryHandler(_fixture.DbContext)
            .Handle(new GetWarehouseShortagesQuery(_wardWarehouseId, null), CancellationToken.None);

        Assert.Contains(result.Value.Lines, l => l.WarehouseId == _wardWarehouseId);
    }

    public void Dispose() => _fixture.Dispose();
}
