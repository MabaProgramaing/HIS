using GreenLand.Application.Features.Inventory.Warehouses.Commands.UpdateWarehouse;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Tests.Features.Inventory.Warehouses;

public class UpdateWarehouseCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _warehouseId;

    public UpdateWarehouseCommandHandlerTests()
    {
        var warehouse = Warehouse.Create("WH1", "Original Name");

        _fixture.DbContext.Warehouses.Add(warehouse);
        _fixture.DbContext.SaveChanges();

        _warehouseId = warehouse.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private UpdateWarehouseCommandHandler CreateHandler() => new(_fixture.UnitOfWork);

    [Fact]
    public async Task Handle_ValidCommand_UpdatesNameButNotCode()
    {
        var command = new UpdateWarehouseCommand(_warehouseId, "New Name");

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var warehouse = await _fixture.DbContext.Warehouses.FindAsync(_warehouseId);
        Assert.Equal("WH1", warehouse!.Code);
        Assert.Equal("New Name", warehouse.Name);
    }

    [Fact]
    public async Task Handle_NonExistentWarehouse_FailsNotFound()
    {
        var command = new UpdateWarehouseCommand(Guid.NewGuid(), "Name");

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Warehouse.NotFound", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_WithOptionalFields_PersistsThem()
    {
        var command = new UpdateWarehouseCommand(
            _warehouseId,
            "New Name",
            WarehouseType.Quarantine,
            ArabicName: "  اسم محدث  ",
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

        var warehouse = await _fixture.DbContext.Warehouses.FindAsync(_warehouseId);
        Assert.Equal(WarehouseType.Quarantine, warehouse!.Type);
        Assert.Equal("اسم محدث", warehouse.ArabicName);
        Assert.Equal("Line1", warehouse.AddressLine1);
        Assert.Equal("Jane Doe", warehouse.ManagerName);
        Assert.True(warehouse.IsDepartmentDestination);
    }

    [Fact]
    public async Task Handle_OmittingArabicName_ClearsIt()
    {
        var warehouse = await _fixture.DbContext.Warehouses.FindAsync(_warehouseId);
        warehouse!.Update("Original Name", arabicName: "اسم عربي");
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var command = new UpdateWarehouseCommand(_warehouseId, "Original Name");
        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var updated = await _fixture.DbContext.Warehouses.FindAsync(_warehouseId);
        Assert.Null(updated!.ArabicName);
    }

    public void Dispose() => _fixture.Dispose();
}
