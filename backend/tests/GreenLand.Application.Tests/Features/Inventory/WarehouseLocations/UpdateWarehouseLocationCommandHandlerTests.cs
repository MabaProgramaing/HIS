using GreenLand.Application.Features.Inventory.WarehouseLocations.Commands.UpdateWarehouseLocation;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Tests.Features.Inventory.WarehouseLocations;

public class UpdateWarehouseLocationCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _locationId;

    public UpdateWarehouseLocationCommandHandlerTests()
    {
        var warehouse = Warehouse.Create("WH1", "Warehouse One");
        var location = WarehouseLocation.Create(warehouse.Id, "LOC1", "Original Name");

        _fixture.DbContext.Warehouses.Add(warehouse);
        _fixture.DbContext.WarehouseLocations.Add(location);
        _fixture.DbContext.SaveChanges();

        _locationId = location.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private UpdateWarehouseLocationCommandHandler CreateHandler() => new(_fixture.UnitOfWork);

    [Fact]
    public async Task Handle_ValidCommand_UpdatesNameButNotCode()
    {
        var command = new UpdateWarehouseLocationCommand(_locationId, "New Name");

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var location = await _fixture.DbContext.WarehouseLocations.FindAsync(_locationId);
        Assert.Equal("LOC1", location!.Code);
        Assert.Equal("New Name", location.Name);
    }

    [Fact]
    public async Task Handle_WithArabicName_PersistsIt()
    {
        var command = new UpdateWarehouseLocationCommand(_locationId, "New Name", " اسم جديد ");

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var location = await _fixture.DbContext.WarehouseLocations.FindAsync(_locationId);
        Assert.Equal("اسم جديد", location!.ArabicName);
    }

    [Fact]
    public async Task Handle_OmittingArabicName_ClearsIt()
    {
        var location = await _fixture.DbContext.WarehouseLocations.FindAsync(_locationId);
        location!.Update("Original Name", "اسم عربي");
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var command = new UpdateWarehouseLocationCommand(_locationId, "Original Name");
        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var updated = await _fixture.DbContext.WarehouseLocations.FindAsync(_locationId);
        Assert.Null(updated!.ArabicName);
    }

    [Fact]
    public async Task Handle_NonExistentLocation_FailsNotFound()
    {
        var command = new UpdateWarehouseLocationCommand(Guid.NewGuid(), "Name");

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("WarehouseLocation.NotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
