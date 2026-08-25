using GreenLand.Application.Features.Inventory.UnitsOfMeasure.Commands.UpdateUnitOfMeasure;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Tests.Features.Inventory.UnitsOfMeasure;

public class UpdateUnitOfMeasureCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _uomId;

    public UpdateUnitOfMeasureCommandHandlerTests()
    {
        var uom = UnitOfMeasure.Create("EA", "Original Name", "الاسم الأصلي");

        _fixture.DbContext.UnitsOfMeasure.Add(uom);
        _fixture.DbContext.SaveChanges();

        _uomId = uom.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private UpdateUnitOfMeasureCommandHandler CreateHandler() => new(_fixture.UnitOfWork);

    [Fact]
    public async Task Handle_ValidCommand_UpdatesNameButNotCode()
    {
        var command = new UpdateUnitOfMeasureCommand(_uomId, "New Name", "اسم جديد");

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var uom = await _fixture.DbContext.UnitsOfMeasure.FindAsync(_uomId);
        Assert.Equal("EA", uom!.Code);
        Assert.Equal("New Name", uom.Name);
        Assert.Equal("اسم جديد", uom.ArabicName);
    }

    [Fact]
    public async Task Handle_NonExistentUnitOfMeasure_FailsNotFound()
    {
        var command = new UpdateUnitOfMeasureCommand(Guid.NewGuid(), "Name", null);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("UnitOfMeasure.NotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
