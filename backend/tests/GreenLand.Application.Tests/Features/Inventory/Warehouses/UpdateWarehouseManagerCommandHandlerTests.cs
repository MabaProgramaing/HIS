using GreenLand.Application.Features.Inventory.Warehouses.Commands.UpdateWarehouseManager;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Tests.Features.Inventory.Warehouses;

public class UpdateWarehouseManagerCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _warehouseId;

    public UpdateWarehouseManagerCommandHandlerTests()
    {
        var warehouse = Warehouse.Create(
            "WH1", "Warehouse One", managerName: "Old Manager", managerContact: "old@example.com");

        _fixture.DbContext.Warehouses.Add(warehouse);
        _fixture.DbContext.SaveChanges();

        _warehouseId = warehouse.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private UpdateWarehouseManagerCommandHandler CreateHandler() => new(_fixture.UnitOfWork);

    [Fact]
    public async Task Handle_ValidCommand_UpdatesOnlyManagerFields()
    {
        var command = new UpdateWarehouseManagerCommand(_warehouseId, "New Manager", "new@example.com");

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var warehouse = await _fixture.DbContext.Warehouses.FindAsync(_warehouseId);
        Assert.Equal("New Manager", warehouse!.ManagerName);
        Assert.Equal("new@example.com", warehouse.ManagerContact);
        Assert.Equal("WH1", warehouse.Code);
        Assert.Equal("Warehouse One", warehouse.Name);
    }

    [Fact]
    public async Task Handle_WithNullFields_ClearsManagerInfo()
    {
        var command = new UpdateWarehouseManagerCommand(_warehouseId, null, null);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var warehouse = await _fixture.DbContext.Warehouses.FindAsync(_warehouseId);
        Assert.Null(warehouse!.ManagerName);
        Assert.Null(warehouse.ManagerContact);
    }

    [Fact]
    public async Task Handle_NonExistentWarehouse_FailsNotFound()
    {
        var command = new UpdateWarehouseManagerCommand(Guid.NewGuid(), "Name", "contact");

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Warehouse.NotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
