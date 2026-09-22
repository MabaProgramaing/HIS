using GreenLand.Application.Features.Billing.CustomDimensions.Commands.CreateCustomDimension;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;

using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.CustomDimensions;

public class CreateCustomDimensionCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    private CreateCustomDimensionCommandHandler CreateHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);

    [Fact]
    public async Task Handle_ValidCustomDimension_CreatesCustomDimension()
    {
        var command = new CreateCustomDimensionCommand("CD1", "Slot A");

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var entity = await _fixture.DbContext.CustomDimensions.FirstAsync(x => x.Id == result.Value);
        Assert.Equal("CD1", entity.Code);
    }

    [Fact]
    public async Task Handle_DuplicateCode_FailsWithConflict()
    {
        _fixture.DbContext.CustomDimensions.Add(CustomDimension.Create("CD1", "Slot A"));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var command = new CreateCustomDimensionCommand("cd1", "Duplicate");

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("CustomDimension.CodeTaken", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
