using GreenLand.Application.Features.Inventory.WarehouseLocations.Commands.SetWarehouseLocationActive;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Tests.Features.Inventory.WarehouseLocations;

public class SetWarehouseLocationActiveCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _locationId;

    public SetWarehouseLocationActiveCommandHandlerTests()
    {
        var warehouse = Warehouse.Create("WH1", "Warehouse One");
        var location = WarehouseLocation.Create(warehouse.Id, "LOC1", "Location One");

        _fixture.DbContext.Warehouses.Add(warehouse);
        _fixture.DbContext.WarehouseLocations.Add(location);
        _fixture.DbContext.SaveChanges();

        _locationId = location.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Handle_DeactivatingAnActiveLocation_SetsIsActiveFalse()
    {
        var handler = new SetWarehouseLocationActiveCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);

        var result = await handler.Handle(new SetWarehouseLocationActiveCommand(_locationId, false), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var location = await _fixture.DbContext.WarehouseLocations.FindAsync(_locationId);
        Assert.False(location!.IsActive);
    }

    [Fact]
    public async Task Handle_ReactivatingADeactivatedLocation_SetsIsActiveTrue()
    {
        var handler = new SetWarehouseLocationActiveCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);

        await handler.Handle(new SetWarehouseLocationActiveCommand(_locationId, false), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await handler.Handle(new SetWarehouseLocationActiveCommand(_locationId, true), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var location = await _fixture.DbContext.WarehouseLocations.FindAsync(_locationId);
        Assert.True(location!.IsActive);
    }

    [Fact]
    public async Task Handle_WithNonExistentLocation_FailsNotFound()
    {
        var handler = new SetWarehouseLocationActiveCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);

        var result = await handler.Handle(new SetWarehouseLocationActiveCommand(Guid.NewGuid(), false), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("WarehouseLocation.NotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
