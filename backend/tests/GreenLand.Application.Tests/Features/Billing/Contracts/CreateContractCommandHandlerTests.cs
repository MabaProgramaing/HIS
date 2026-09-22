using GreenLand.Application.Features.Billing.Contracts.Commands.CreateContract;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;

using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.Contracts;

public class CreateContractCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    private CreateContractCommandHandler CreateHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);

    [Fact]
    public async Task Handle_ValidContract_CreatesContract()
    {
        var command = new CreateContractCommand("CT1", "SVC-2026-01");

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var entity = await _fixture.DbContext.Contracts.FirstAsync(x => x.Id == result.Value);
        Assert.Equal("CT1", entity.Code);
    }

    [Fact]
    public async Task Handle_DuplicateCode_FailsWithConflict()
    {
        _fixture.DbContext.Contracts.Add(Contract.Create("CT1", "SVC-2026-01"));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var command = new CreateContractCommand("ct1", "Duplicate");

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Contract.CodeTaken", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
