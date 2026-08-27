using GreenLand.Application.Features.Inventory.Warehouses.Commands.SetWarehouseActive;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Tests.Features.Inventory.Warehouses;

public class SetWarehouseActiveCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _warehouseId;

    public SetWarehouseActiveCommandHandlerTests()
    {
        var warehouse = Warehouse.Create("WH1", "Warehouse One");

        _fixture.DbContext.Warehouses.Add(warehouse);
        _fixture.DbContext.SaveChanges();

        _warehouseId = warehouse.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Handle_DeactivatingAnActiveWarehouse_SetsIsActiveFalse()
    {
        var handler = new SetWarehouseActiveCommandHandler(_fixture.UnitOfWork);

        var result = await handler.Handle(new SetWarehouseActiveCommand(_warehouseId, false), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var warehouse = await _fixture.DbContext.Warehouses.FindAsync(_warehouseId);
        Assert.False(warehouse!.IsActive);
    }

    [Fact]
    public async Task Handle_ReactivatingADeactivatedWarehouse_SetsIsActiveTrue()
    {
        var handler = new SetWarehouseActiveCommandHandler(_fixture.UnitOfWork);

        await handler.Handle(new SetWarehouseActiveCommand(_warehouseId, false), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await handler.Handle(new SetWarehouseActiveCommand(_warehouseId, true), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var warehouse = await _fixture.DbContext.Warehouses.FindAsync(_warehouseId);
        Assert.True(warehouse!.IsActive);
    }

    [Fact]
    public async Task Handle_WithNonExistentWarehouse_FailsNotFound()
    {
        var handler = new SetWarehouseActiveCommandHandler(_fixture.UnitOfWork);

        var result = await handler.Handle(new SetWarehouseActiveCommand(Guid.NewGuid(), false), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Warehouse.NotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
