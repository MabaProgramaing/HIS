using GreenLand.Application.Features.Billing.ProfitCenters.Commands.CreateProfitCenter;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.ProfitCenters;

public class CreateProfitCenterCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    private CreateProfitCenterCommandHandler CreateHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);

    [Fact]
    public async Task Handle_ValidProfitCenter_CreatesProfitCenter()
    {
        var command = new CreateProfitCenterCommand("PC1", "Retail Division");

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var profitCenter = await _fixture.DbContext.ProfitCenters.FirstAsync(p => p.Id == result.Value);
        Assert.Equal("PC1", profitCenter.Code);
    }

    [Fact]
    public async Task Handle_DuplicateCode_FailsWithConflict()
    {
        _fixture.DbContext.ProfitCenters.Add(ProfitCenter.Create("PC1", "Retail Division"));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var command = new CreateProfitCenterCommand("pc1", "Duplicate");

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("ProfitCenter.CodeTaken", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
