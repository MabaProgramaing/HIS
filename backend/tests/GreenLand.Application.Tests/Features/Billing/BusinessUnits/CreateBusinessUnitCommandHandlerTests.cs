using GreenLand.Application.Features.Billing.BusinessUnits.Commands.CreateBusinessUnit;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;

using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.BusinessUnits;

public class CreateBusinessUnitCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    private CreateBusinessUnitCommandHandler CreateHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);

    [Fact]
    public async Task Handle_ValidBusinessUnit_CreatesBusinessUnit()
    {
        var command = new CreateBusinessUnitCommand("BU1", "Retail Segment");

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var entity = await _fixture.DbContext.BusinessUnits.FirstAsync(x => x.Id == result.Value);
        Assert.Equal("BU1", entity.Code);
    }

    [Fact]
    public async Task Handle_DuplicateCode_FailsWithConflict()
    {
        _fixture.DbContext.BusinessUnits.Add(BusinessUnit.Create("BU1", "Retail Segment"));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var command = new CreateBusinessUnitCommand("bu1", "Duplicate");

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("BusinessUnit.CodeTaken", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
