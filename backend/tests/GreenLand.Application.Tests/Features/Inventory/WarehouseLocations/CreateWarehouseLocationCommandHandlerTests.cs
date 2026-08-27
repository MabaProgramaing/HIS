using GreenLand.Application.Features.Inventory.WarehouseLocations.Commands.CreateWarehouseLocation;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Tests.Features.Inventory.WarehouseLocations;

public class CreateWarehouseLocationCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _warehouseId;
    private readonly Guid _otherWarehouseId;

    public CreateWarehouseLocationCommandHandlerTests()
    {
        var warehouse = Warehouse.Create("WH1", "Warehouse One");
        var otherWarehouse = Warehouse.Create("WH2", "Warehouse Two");

        _fixture.DbContext.Warehouses.Add(warehouse);
        _fixture.DbContext.Warehouses.Add(otherWarehouse);
        _fixture.DbContext.SaveChanges();

        _warehouseId = warehouse.Id;
        _otherWarehouseId = otherWarehouse.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private CreateWarehouseLocationCommandHandler CreateHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);

    [Fact]
    public async Task Handle_ValidCommand_CreatesLocation()
    {
        var command = new CreateWarehouseLocationCommand(_warehouseId, "LOC1", "Location One");

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var location = await _fixture.DbContext.WarehouseLocations.FindAsync(result.Value);
        Assert.NotNull(location);
        Assert.Equal("LOC1", location!.Code);
        Assert.Equal(_warehouseId, location.WarehouseId);
    }

    [Fact]
    public async Task Handle_WithArabicName_PersistsIt()
    {
        var command = new CreateWarehouseLocationCommand(_warehouseId, "LOC2", "Location Two", " موقع اثنان ");

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var location = await _fixture.DbContext.WarehouseLocations.FindAsync(result.Value);
        Assert.Equal("موقع اثنان", location!.ArabicName);
    }

    [Fact]
    public async Task Handle_WithoutArabicName_PersistsNull()
    {
        var command = new CreateWarehouseLocationCommand(_warehouseId, "LOC3", "Location Three");

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var location = await _fixture.DbContext.WarehouseLocations.FindAsync(result.Value);
        Assert.Null(location!.ArabicName);
    }

    [Fact]
    public async Task Handle_NonExistentWarehouse_FailsValidation()
    {
        var command = new CreateWarehouseLocationCommand(Guid.NewGuid(), "LOC1", "Location One");

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("WarehouseLocation.InvalidWarehouse", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_DuplicateCodeInSameWarehouse_FailsConflict()
    {
        await CreateHandler().Handle(new CreateWarehouseLocationCommand(_warehouseId, "DUP1", "First"), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new CreateWarehouseLocationCommand(_warehouseId, "DUP1", "Second"), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("WarehouseLocation.CodeTaken", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_DuplicateCodeDifferentCasingInSameWarehouse_FailsConflict()
    {
        await CreateHandler().Handle(new CreateWarehouseLocationCommand(_warehouseId, "dup2", "First"), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new CreateWarehouseLocationCommand(_warehouseId, "DUP2", "Second"), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("WarehouseLocation.CodeTaken", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_SameCodeInDifferentWarehouse_Succeeds()
    {
        await CreateHandler().Handle(new CreateWarehouseLocationCommand(_warehouseId, "SHARED", "First"), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new CreateWarehouseLocationCommand(_otherWarehouseId, "SHARED", "Second"), CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    public void Dispose() => _fixture.Dispose();
}
