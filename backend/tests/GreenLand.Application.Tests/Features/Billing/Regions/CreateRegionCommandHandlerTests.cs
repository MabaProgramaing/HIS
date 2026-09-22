using GreenLand.Application.Features.Billing.Regions.Commands.CreateRegion;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;

using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.Regions;

public class CreateRegionCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    private CreateRegionCommandHandler CreateHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);

    [Fact]
    public async Task Handle_ValidRegion_CreatesRegion()
    {
        var command = new CreateRegionCommand("RG1", "North");

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var entity = await _fixture.DbContext.Regions.FirstAsync(x => x.Id == result.Value);
        Assert.Equal("RG1", entity.Code);
    }

    [Fact]
    public async Task Handle_DuplicateCode_FailsWithConflict()
    {
        _fixture.DbContext.Regions.Add(Region.Create("RG1", "North"));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var command = new CreateRegionCommand("rg1", "Duplicate");

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Region.CodeTaken", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
