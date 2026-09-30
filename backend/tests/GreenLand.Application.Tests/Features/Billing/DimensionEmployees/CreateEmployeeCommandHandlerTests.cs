using GreenLand.Application.Features.Billing.DimensionEmployees.Commands.CreateEmployee;
using GreenLand.Application.Tests.TestDoubles;

using BillingEmployee = GreenLand.Domain.Entities.Billing.Employee;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.DimensionEmployees;

public class CreateEmployeeCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    private CreateEmployeeCommandHandler CreateHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);

    [Fact]
    public async Task Handle_ValidEmployee_CreatesEmployee()
    {
        var command = new CreateEmployeeCommand("EM1", "J. Doe");

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var entity = await _fixture.DbContext.BillingEmployees.FirstAsync(x => x.Id == result.Value);
        Assert.Equal("EM1", entity.Code);
    }

    [Fact]
    public async Task Handle_DuplicateCode_FailsWithConflict()
    {
        _fixture.DbContext.BillingEmployees.Add(BillingEmployee.Create("EM1", "J. Doe"));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var command = new CreateEmployeeCommand("em1", "Duplicate");

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("DimensionEmployee.CodeTaken", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
