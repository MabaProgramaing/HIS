using GreenLand.Application.Features.Inventory.UnitsOfMeasure.Commands.CreateUnitOfMeasure;
using GreenLand.Application.Tests.TestDoubles;

namespace GreenLand.Application.Tests.Features.Inventory.UnitsOfMeasure;

public class CreateUnitOfMeasureCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    private CreateUnitOfMeasureCommandHandler CreateHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);

    [Fact]
    public async Task Handle_ValidCommand_CreatesUnitOfMeasure()
    {
        var command = new CreateUnitOfMeasureCommand("EA", "Each", "قطعة");

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var uom = await _fixture.DbContext.UnitsOfMeasure.FindAsync(result.Value);
        Assert.NotNull(uom);
        Assert.Equal("EA", uom!.Code);
        Assert.Equal("Each", uom.Name);
        Assert.Equal("قطعة", uom.ArabicName);
    }

    [Fact]
    public async Task Handle_DuplicateCode_FailsConflict()
    {
        await CreateHandler().Handle(new CreateUnitOfMeasureCommand("DUP1", "First", null), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new CreateUnitOfMeasureCommand("DUP1", "Second", null), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("UnitOfMeasure.CodeTaken", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_DuplicateCodeDifferentCasing_FailsConflict()
    {
        await CreateHandler().Handle(new CreateUnitOfMeasureCommand("dup2", "First", null), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new CreateUnitOfMeasureCommand("DUP2", "Second", null), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("UnitOfMeasure.CodeTaken", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
