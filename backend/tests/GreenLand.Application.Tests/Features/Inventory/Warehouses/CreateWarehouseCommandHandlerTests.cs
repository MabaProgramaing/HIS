using GreenLand.Application.Features.Inventory.Warehouses.Commands.CreateWarehouse;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Tests.Features.Inventory.Warehouses;

public class CreateWarehouseCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    private CreateWarehouseCommandHandler CreateHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);

    [Fact]
    public async Task Handle_ValidCommand_CreatesWarehouse()
    {
        var command = new CreateWarehouseCommand("WH1", "Warehouse One");

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var warehouse = await _fixture.DbContext.Warehouses.FindAsync(result.Value);
        Assert.NotNull(warehouse);
        Assert.Equal("WH1", warehouse!.Code);
        Assert.Equal("Warehouse One", warehouse.Name);
    }

    [Fact]
    public async Task Handle_DuplicateCode_FailsConflict()
    {
        await CreateHandler().Handle(new CreateWarehouseCommand("DUP1", "First"), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new CreateWarehouseCommand("DUP1", "Second"), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Warehouse.CodeTaken", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_DuplicateCodeDifferentCasing_FailsConflict()
    {
        await CreateHandler().Handle(new CreateWarehouseCommand("dup2", "First"), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new CreateWarehouseCommand("DUP2", "Second"), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Warehouse.CodeTaken", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_WithOptionalFields_PersistsThem()
    {
        var command = new CreateWarehouseCommand(
            "WH2",
            "Cold Store",
            WarehouseType.ColdStorage,
            ArabicName: " مخزن بارد ",
            AddressLine1: "Line1",
            AddressLine2: "Line2",
            City: "Amman",
            Region: "Central",
            ManagerName: "Jane Doe",
            ManagerContact: "jane@example.com",
            CapacityNotes: "approx. 50 pallet positions",
            IsDepartmentDestination: true);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var warehouse = await _fixture.DbContext.Warehouses.FindAsync(result.Value);
        Assert.NotNull(warehouse);
        Assert.Equal(WarehouseType.ColdStorage, warehouse!.Type);
        Assert.Equal("مخزن بارد", warehouse.ArabicName);
        Assert.Equal("Line1", warehouse.AddressLine1);
        Assert.Equal("Line2", warehouse.AddressLine2);
        Assert.Equal("Amman", warehouse.City);
        Assert.Equal("Central", warehouse.Region);
        Assert.Equal("Jane Doe", warehouse.ManagerName);
        Assert.Equal("jane@example.com", warehouse.ManagerContact);
        Assert.Equal("approx. 50 pallet positions", warehouse.CapacityNotes);
        Assert.True(warehouse.IsDepartmentDestination);
    }

    [Fact]
    public async Task Handle_WithoutOptionalFields_PersistsNullsAndDefaultType()
    {
        var command = new CreateWarehouseCommand("WH3", "Basic Warehouse");

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var warehouse = await _fixture.DbContext.Warehouses.FindAsync(result.Value);
        Assert.NotNull(warehouse);
        Assert.Equal(WarehouseType.MainWarehouse, warehouse!.Type);
        Assert.Null(warehouse.AddressLine1);
        Assert.Null(warehouse.ManagerName);
        Assert.Null(warehouse.ArabicName);
        Assert.False(warehouse.IsDepartmentDestination);
    }

    [Fact]
    public async Task Handle_ArabicNameWhitespace_PersistsNull()
    {
        var command = new CreateWarehouseCommand("WH4", "Whitespace Warehouse", ArabicName: "   ");

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var warehouse = await _fixture.DbContext.Warehouses.FindAsync(result.Value);
        Assert.Null(warehouse!.ArabicName);
    }

    public void Dispose() => _fixture.Dispose();
}
