using GreenLand.Application.Features.Inventory.CycleCounts.Commands.CreateCycleCount;
using GreenLand.Application.Features.Inventory.CycleCounts.Commands.SeedCycleCountFromRfidReads;
using GreenLand.Application.Features.Inventory.CycleCounts.Commands.StartCycleCount;
using GreenLand.Application.Features.Inventory.Ledger.Commands.PostInventoryTransaction;
using GreenLand.Application.Features.Inventory.Rfid;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Inventory.CycleCounts;

/// <summary>
/// RFID as an input to counting (spec §26). What matters is that a portal session becomes counted
/// quantities on the right lines without inventing lines beside the ones the ledger snapshot made,
/// that what the portal could not count comes back as an exception rather than silently as zero,
/// and that running the seed twice over the same window says the same thing twice.
/// </summary>
public class SeedCycleCountFromRfidReadsTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeDateTimeProvider _clock = new();

    private readonly Guid _itemAId;
    private readonly Guid _itemBId;
    private readonly Guid _warehouseId;
    private readonly Guid _otherWarehouseId;
    private readonly Guid _shelfId;

    private static readonly DateTimeOffset SessionStart = new(2026, 9, 12, 8, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset SessionEnd = SessionStart.AddHours(1);

    public SeedCycleCountFromRfidReadsTests()
    {
        var category = ItemCategory.Create("CAT1", "Category 1");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var itemA = Item.Create("ITEMA", "Item A", category.Id, uom.Id);
        var itemB = Item.Create("ITEMB", "Item B", category.Id, uom.Id);
        var warehouse = Warehouse.Create("WH-MAIN", "Main Warehouse");
        var otherWarehouse = Warehouse.Create("WH-OTHER", "Other Warehouse");
        var shelf = WarehouseLocation.Create(warehouse.Id, "SHELF-1", "Shelf 1");

        _fixture.DbContext.ItemCategories.Add(category);
        _fixture.DbContext.UnitsOfMeasure.Add(uom);
        _fixture.DbContext.Items.AddRange(itemA, itemB);
        _fixture.DbContext.Warehouses.AddRange(warehouse, otherWarehouse);
        _fixture.DbContext.WarehouseLocations.Add(shelf);
        _fixture.DbContext.SaveChanges();

        _itemAId = itemA.Id;
        _itemBId = itemB.Id;
        _warehouseId = warehouse.Id;
        _otherWarehouseId = otherWarehouse.Id;
        _shelfId = shelf.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private SeedCycleCountFromRfidReadsCommandHandler SeedHandler() => new(_fixture.DbContext, _fixture.UnitOfWork);

    private async Task StockAsync(Guid itemId, decimal quantity)
    {
        var result = await new PostInventoryTransactionCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _fixture.ConcurrencyLock, new FakeCurrentUserService(), new FakeDateTimeProvider())
            .Handle(new PostInventoryTransactionCommand(InventoryTransactionType.OpeningBalance, itemId, _warehouseId, quantity, null, null, null),
                CancellationToken.None);
        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();
    }

    /// <summary>A count over the given items, already started, the way a counter would find it.</summary>
    private async Task<Guid> StartedCountAsync(params Guid[] itemIds)
    {
        var created = await new CreateCycleCountCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _fixture.DocumentNumberGenerator)
            .Handle(new CreateCycleCountCommand(_warehouseId, new DateOnly(2026, 9, 12), null, itemIds), CancellationToken.None);
        Assert.True(created.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var started = await new StartCycleCountCommandHandler(_fixture.DbContext, _fixture.UnitOfWork)
            .Handle(new StartCycleCountCommand(created.Value, false), CancellationToken.None);
        Assert.True(started.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        return created.Value;
    }

    /// <summary>Registers a tag by a synthetic 24-hex EPC and binds it as asked. Returns the EPC.</summary>
    private async Task<string> TagAsync(int n, Guid? itemId, Guid? lotId = null, Guid? serialId = null, bool retired = false)
    {
        var epc = $"E2{n:D22}";
        var result = await new RegisterRfidTagCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock)
            .Handle(new RegisterRfidTagCommand(epc, itemId, lotId, serialId), CancellationToken.None);
        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Code : string.Empty);

        if (retired)
        {
            var tag = await _fixture.DbContext.RfidTags.SingleAsync(t => t.Id == result.Value);
            tag.Retire();
            await _fixture.DbContext.SaveChangesAsync();
        }

        _fixture.DbContext.ChangeTracker.Clear();
        return epc;
    }

    private async Task ReadAsync(Guid? locationId, DateTimeOffset at, params string[] epcs)
    {
        var result = await new IngestRfidReadsCommandHandler(_fixture.UnitOfWork, _fixture.DbContext)
            .Handle(new IngestRfidReadsCommand("PORTAL-1", epcs.Select(e => new RfidReadInput(e, at)).ToList(), _warehouseId, locationId),
                CancellationToken.None);
        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private async Task<CycleCount> LoadAsync(Guid id)
    {
        _fixture.DbContext.ChangeTracker.Clear();
        return await _fixture.DbContext.CycleCounts.AsNoTracking().Include(c => c.Lines).SingleAsync(c => c.Id == id);
    }

    [Fact]
    public async Task Seeding_RecordsOneUnitPerTagSeen_OnTheItemsExistingLine()
    {
        await StockAsync(_itemAId, 5m);
        var countId = await StartedCountAsync(_itemAId, _itemBId);

        var tags = new[] { await TagAsync(1, _itemAId), await TagAsync(2, _itemAId), await TagAsync(3, _itemAId) };
        // The portal sees each tag more than once; a tag is still one unit.
        await ReadAsync(_shelfId, SessionStart.AddMinutes(5), tags);
        await ReadAsync(_shelfId, SessionStart.AddMinutes(6), tags[0], tags[1]);

        var result = await SeedHandler().Handle(
            new SeedCycleCountFromRfidReadsCommand(countId, _shelfId, SessionStart, SessionEnd), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Code : string.Empty);
        Assert.Equal(5, result.Value.ReadsInWindow);
        Assert.Equal(3, result.Value.TagsMatched);
        Assert.Equal(1, result.Value.LinesUpdated);
        Assert.Equal(0, result.Value.LinesAdded);
        Assert.Empty(result.Value.Exceptions);

        var count = await LoadAsync(countId);
        Assert.Equal(2, count.Lines.Count);

        var lineA = count.Lines.Single(l => l.ItemId == _itemAId);
        Assert.Equal(5m, lineA.ExpectedQuantity);
        Assert.Equal(3m, lineA.CountedQuantity);
        Assert.Equal(-2m, lineA.Variance);

        // Nothing was read for B: it stays uncounted, an exception for a person to confirm.
        Assert.Null(count.Lines.Single(l => l.ItemId == _itemBId).CountedQuantity);
    }

    [Fact]
    public async Task Seeding_AddsALineForAnItemTheCountDidNotExpect()
    {
        await StockAsync(_itemBId, 4m);
        var countId = await StartedCountAsync(_itemAId);

        await ReadAsync(_shelfId, SessionStart.AddMinutes(1), await TagAsync(1, _itemBId));

        var result = await SeedHandler().Handle(
            new SeedCycleCountFromRfidReadsCommand(countId, _shelfId, SessionStart, SessionEnd), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, result.Value.LinesAdded);

        var added = (await LoadAsync(countId)).Lines.Single(l => l.ItemId == _itemBId);
        Assert.Equal(4m, added.ExpectedQuantity);
        Assert.Equal(1m, added.CountedQuantity);
        Assert.Equal(_shelfId, added.LocationId);
    }

    [Fact]
    public async Task ALotBoundTag_RollsUpIntoTheItemLine_RatherThanSittingBesideIt()
    {
        var lot = StockLot.Create(_itemAId, "LOT-1");
        _fixture.DbContext.StockLots.Add(lot);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var countId = await StartedCountAsync(_itemAId);
        await ReadAsync(_shelfId, SessionStart.AddMinutes(1), await TagAsync(1, _itemAId, lot.Id), await TagAsync(2, _itemAId));

        var result = await SeedHandler().Handle(
            new SeedCycleCountFromRfidReadsCommand(countId, _shelfId, SessionStart, SessionEnd), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(0, result.Value.LinesAdded);

        // One item line, counted at two: a second lot-level line would have left this one uncounted
        // and posted two adjustments for one shelf.
        var line = Assert.Single((await LoadAsync(countId)).Lines);
        Assert.Equal(2m, line.CountedQuantity);
    }

    [Fact]
    public async Task TagsThatCannotBeCounted_ComeBackAsExceptions_NotAsZero()
    {
        var countId = await StartedCountAsync(_itemAId);

        var unbound = await TagAsync(1, itemId: null);
        var retired = await TagAsync(2, _itemAId, retired: true);
        const string unregistered = "E20000000000000000000099";

        await ReadAsync(_shelfId, SessionStart.AddMinutes(1), unbound, retired, unregistered, unregistered);

        var result = await SeedHandler().Handle(
            new SeedCycleCountFromRfidReadsCommand(countId, _shelfId, SessionStart, SessionEnd), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(0, result.Value.TagsMatched);

        Assert.Collection(result.Value.Exceptions,
            e => { Assert.Equal(RfidSeedExceptionReason.UnknownTag, e.Reason); Assert.Equal(unregistered, e.Epc); Assert.Equal(2, e.ReadCount); },
            e => { Assert.Equal(RfidSeedExceptionReason.UnboundTag, e.Reason); Assert.Equal(unbound, e.Epc); },
            e => { Assert.Equal(RfidSeedExceptionReason.RetiredTag, e.Reason); Assert.Equal(retired, e.Epc); });

        Assert.Null(Assert.Single((await LoadAsync(countId)).Lines).CountedQuantity);
    }

    [Fact]
    public async Task OnlyReadsInsideTheWindowAndAtThePlace_Count()
    {
        var countId = await StartedCountAsync(_itemAId);
        var inWindow = await TagAsync(1, _itemAId);
        var beforeWindow = await TagAsync(2, _itemAId);
        var elsewhere = await TagAsync(3, _itemAId);

        await ReadAsync(_shelfId, SessionStart.AddMinutes(1), inWindow);
        await ReadAsync(_shelfId, SessionStart.AddMinutes(-1), beforeWindow);
        // Seen in the warehouse but not at the shelf being counted.
        await ReadAsync(null, SessionStart.AddMinutes(1), elsewhere);

        var atShelf = await SeedHandler().Handle(
            new SeedCycleCountFromRfidReadsCommand(countId, _shelfId, SessionStart, SessionEnd), CancellationToken.None);
        Assert.Equal(1m, Assert.Single((await LoadAsync(countId)).Lines).CountedQuantity);
        Assert.Equal(1, atShelf.Value.ReadsInWindow);

        // Without a location the whole warehouse's reads in the window count: shelf + elsewhere.
        var wholeWarehouse = await SeedHandler().Handle(
            new SeedCycleCountFromRfidReadsCommand(countId, null, SessionStart, SessionEnd), CancellationToken.None);
        Assert.Equal(2, wholeWarehouse.Value.TagsMatched);
        Assert.Equal(2m, Assert.Single((await LoadAsync(countId)).Lines).CountedQuantity);
    }

    [Fact]
    public async Task ReseedingTheSameWindow_ChangesNothing()
    {
        var countId = await StartedCountAsync(_itemAId);
        await ReadAsync(_shelfId, SessionStart.AddMinutes(1), await TagAsync(1, _itemAId), await TagAsync(2, _itemBId));

        var first = await SeedHandler().Handle(
            new SeedCycleCountFromRfidReadsCommand(countId, _shelfId, SessionStart, SessionEnd), CancellationToken.None);
        var second = await SeedHandler().Handle(
            new SeedCycleCountFromRfidReadsCommand(countId, _shelfId, SessionStart, SessionEnd), CancellationToken.None);

        Assert.True(first.IsSuccess);
        Assert.True(second.IsSuccess);
        Assert.Equal(1, first.Value.LinesAdded);
        // The line B needed the first time now exists and is matched, not created again.
        Assert.Equal(0, second.Value.LinesAdded);
        Assert.Equal(2, second.Value.LinesUpdated);

        var count = await LoadAsync(countId);
        Assert.Equal(2, count.Lines.Count);
        Assert.All(count.Lines, l => Assert.Equal(1m, l.CountedQuantity));
    }

    [Fact]
    public async Task APlannedCount_CannotBeSeeded()
    {
        var created = await new CreateCycleCountCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _fixture.DocumentNumberGenerator)
            .Handle(new CreateCycleCountCommand(_warehouseId, new DateOnly(2026, 9, 12), null, [_itemAId]), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await SeedHandler().Handle(
            new SeedCycleCountFromRfidReadsCommand(created.Value, _shelfId, SessionStart, SessionEnd), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("CycleCount.NotInProgress", result.FirstError.Code);
    }

    [Fact]
    public async Task ALocationInAnotherWarehouse_IsRefused()
    {
        var elsewhere = WarehouseLocation.Create(_otherWarehouseId, "SHELF-X", "Elsewhere");
        _fixture.DbContext.WarehouseLocations.Add(elsewhere);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var countId = await StartedCountAsync(_itemAId);

        var result = await SeedHandler().Handle(
            new SeedCycleCountFromRfidReadsCommand(countId, elsewhere.Id, SessionStart, SessionEnd), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("CycleCount.LocationNotInWarehouse", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
