using GreenLand.Application.Features.Billing.CostCenters.Commands.CreateCostCenter;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.CostCenters;

public class CreateCostCenterCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    private CreateCostCenterCommandHandler CreateHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);

    [Fact]
    public async Task Handle_ValidCostCenter_CreatesCostCenter()
    {
        var command = new CreateCostCenterCommand("CC1", "Operations", null);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var costCenter = await _fixture.DbContext.BillingCostCenters.FirstAsync(c => c.Id == result.Value);
        Assert.Equal("CC1", costCenter.Code);
    }

    [Fact]
    public async Task Handle_ValidParent_CreatesChildCostCenter()
    {
        var parent = CostCenter.Create("CC1", "Operations", null);
        _fixture.DbContext.BillingCostCenters.Add(parent);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var command = new CreateCostCenterCommand("CC1-A", "Operations Sub A", parent.Id);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var child = await _fixture.DbContext.BillingCostCenters.FirstAsync(c => c.Id == result.Value);
        Assert.Equal(parent.Id, child.ParentCostCenterId);
    }

    [Fact]
    public async Task Handle_NonExistentParent_FailsNotFound()
    {
        var command = new CreateCostCenterCommand("CC1", "Operations", Guid.NewGuid());

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("CostCenter.ParentNotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
