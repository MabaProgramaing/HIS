using GreenLand.Application.Features.Billing.Departments.Commands.CreateDepartment;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;

using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.Departments;

public class CreateDepartmentCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    private CreateDepartmentCommandHandler CreateHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);

    [Fact]
    public async Task Handle_ValidDepartment_CreatesDepartment()
    {
        var command = new CreateDepartmentCommand("DP1", "Finance");

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var entity = await _fixture.DbContext.Departments.FirstAsync(x => x.Id == result.Value);
        Assert.Equal("DP1", entity.Code);
    }

    [Fact]
    public async Task Handle_DuplicateCode_FailsWithConflict()
    {
        _fixture.DbContext.Departments.Add(Department.Create("DP1", "Finance"));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var command = new CreateDepartmentCommand("dp1", "Duplicate");

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Department.CodeTaken", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
