using GreenLand.Application.Features.Billing.Branches.Commands.CreateBranch;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;

using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.Branches;

public class CreateBranchCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    private CreateBranchCommandHandler CreateHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);

    [Fact]
    public async Task Handle_ValidBranch_CreatesBranch()
    {
        var command = new CreateBranchCommand("BR1", "Main Branch");

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var entity = await _fixture.DbContext.Branches.FirstAsync(x => x.Id == result.Value);
        Assert.Equal("BR1", entity.Code);
    }

    [Fact]
    public async Task Handle_DuplicateCode_FailsWithConflict()
    {
        _fixture.DbContext.Branches.Add(Branch.Create("BR1", "Main Branch"));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var command = new CreateBranchCommand("br1", "Duplicate");

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Branch.CodeTaken", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
