using GreenLand.Application.Features.Inventory.Warehouses.Commands.CreateWarehouse;
using GreenLand.Application.Tests.TestDoubles;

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

    public void Dispose() => _fixture.Dispose();
}
