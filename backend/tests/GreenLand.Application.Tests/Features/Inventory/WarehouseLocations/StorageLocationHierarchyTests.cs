using GreenLand.Application.Features.Inventory.Ledger.Commands.PostInventoryTransaction;
using GreenLand.Application.Features.Inventory.WarehouseLocations.Commands.CreateWarehouseLocation;
using GreenLand.Application.Features.Inventory.WarehouseLocations.Commands.SetWarehouseLocationActive;
using GreenLand.Application.Features.Inventory.WarehouseLocations.Queries.GetPutawaySuggestion;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Inventory.WarehouseLocations;

/// <summary>Spec §8: storage-location hierarchy integrity, the "can't deactivate a non-empty location" rule, and putaway ranking.</summary>
public class StorageLocationHierarchyTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _warehouseId;
    private readonly Guid _otherWarehouseId;
    private readonly Guid _itemId;
    private readonly Guid _categoryId;

    public StorageLocationHierarchyTests()
    {
        var category = ItemCategory.Create("CAT", "Category");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var item = Item.Create("ITM", "Item", category.Id, uom.Id);
        var warehouse = Warehouse.Create("WH", "Warehouse");
        var other = Warehouse.Create("WH2", "Other");
        _fixture.DbContext.AddRange(category, uom, item, warehouse, other);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _categoryId = category.Id;
        _itemId = item.Id;
        _warehouseId = warehouse.Id;
        _otherWarehouseId = other.Id;
    }

    private CreateWarehouseLocationCommandHandler CreateHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);

    [Fact]
    public async Task Create_WithParentInAnotherWarehouse_Fails()
    {
        var parent = await CreateHandler().Handle(
            new CreateWarehouseLocationCommand(_otherWarehouseId, "Z1", "Zone 1", Level: StorageLocationLevel.Zone),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(
            new CreateWarehouseLocationCommand(_warehouseId, "R1", "Rack 1", ParentLocationId: parent.Value,
                Level: StorageLocationLevel.Rack),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("WarehouseLocation.InvalidParent", result.FirstError.Code);
    }

    [Fact]
    public async Task Create_WithParentInSameWarehouse_Succeeds()
    {
        var parent = await CreateHandler().Handle(
            new CreateWarehouseLocationCommand(_warehouseId, "Z1", "Zone 1", Level: StorageLocationLevel.Zone),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var child = await CreateHandler().Handle(
            new CreateWarehouseLocationCommand(_warehouseId, "R1", "Rack 1", ParentLocationId: parent.Value,
                Level: StorageLocationLevel.Rack),
            CancellationToken.None);

        Assert.True(child.IsSuccess);
    }

    [Fact]
    public async Task SetActive_False_OnALocationWithStock_Fails()
    {
        var location = await CreateHandler().Handle(
            new CreateWarehouseLocationCommand(_warehouseId, "B1", "Bin 1", Level: StorageLocationLevel.Bin),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var post = new PostInventoryTransactionCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _fixture.ConcurrencyLock, new FakeCurrentUserService(), new FakeDateTimeProvider());
        Assert.True((await post.Handle(
            new PostInventoryTransactionCommand(InventoryTransactionType.OpeningBalance, _itemId, _warehouseId, 10m, location.Value, null, null),
            CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var deactivate = new SetWarehouseLocationActiveCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);
        var result = await deactivate.Handle(new SetWarehouseLocationActiveCommand(location.Value, false), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("WarehouseLocation.NotEmpty", result.FirstError.Code);
    }

    [Fact]
    public async Task PutawaySuggestion_RanksLocationsWithRoomBeforeFullOnes_AndExcludesWrongCategory()
    {
        await CreateHandler().Handle(
            new CreateWarehouseLocationCommand(_warehouseId, "BIG", "Big Bin", Level: StorageLocationLevel.Bin, Capacity: 1000m),
            CancellationToken.None);
        await CreateHandler().Handle(
            new CreateWarehouseLocationCommand(_warehouseId, "SMALL", "Small Bin", Level: StorageLocationLevel.Bin, Capacity: 5m),
            CancellationToken.None);
        await CreateHandler().Handle(
            new CreateWarehouseLocationCommand(_warehouseId, "WRONGCAT", "Wrong Category Bin", Level: StorageLocationLevel.Bin,
                Capacity: 1000m, AllowedCategoryId: Guid.NewGuid()),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = new GetPutawaySuggestionQueryHandler(_fixture.DbContext);
        var result = await handler.Handle(new GetPutawaySuggestionQuery(_warehouseId, _itemId, 100m), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Count); // wrong-category bin excluded
        Assert.Equal("BIG", result.Value[0].Code); // has room for 100
        Assert.Equal("SMALL", result.Value[1].Code);
    }

    public void Dispose() => _fixture.Dispose();
}
