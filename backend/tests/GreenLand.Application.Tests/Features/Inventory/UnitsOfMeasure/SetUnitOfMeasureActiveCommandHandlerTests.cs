using GreenLand.Application.Features.Inventory.UnitsOfMeasure.Commands.SetUnitOfMeasureActive;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Tests.Features.Inventory.UnitsOfMeasure;

public class SetUnitOfMeasureActiveCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _uomId;

    public SetUnitOfMeasureActiveCommandHandlerTests()
    {
        var uom = UnitOfMeasure.Create("EA", "Each");

        _fixture.DbContext.UnitsOfMeasure.Add(uom);
        _fixture.DbContext.SaveChanges();

        _uomId = uom.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Handle_DeactivatingAnActiveUom_SetsIsActiveFalse()
    {
        var handler = new SetUnitOfMeasureActiveCommandHandler(_fixture.UnitOfWork);

        var result = await handler.Handle(new SetUnitOfMeasureActiveCommand(_uomId, false), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var uom = await _fixture.DbContext.UnitsOfMeasure.FindAsync(_uomId);
        Assert.False(uom!.IsActive);
    }

    [Fact]
    public async Task Handle_ReactivatingADeactivatedUom_SetsIsActiveTrue()
    {
        var handler = new SetUnitOfMeasureActiveCommandHandler(_fixture.UnitOfWork);

        await handler.Handle(new SetUnitOfMeasureActiveCommand(_uomId, false), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await handler.Handle(new SetUnitOfMeasureActiveCommand(_uomId, true), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var uom = await _fixture.DbContext.UnitsOfMeasure.FindAsync(_uomId);
        Assert.True(uom!.IsActive);
    }

    [Fact]
    public async Task Handle_WithNonExistentUom_FailsNotFound()
    {
        var handler = new SetUnitOfMeasureActiveCommandHandler(_fixture.UnitOfWork);

        var result = await handler.Handle(new SetUnitOfMeasureActiveCommand(Guid.NewGuid(), false), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("UnitOfMeasure.NotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
