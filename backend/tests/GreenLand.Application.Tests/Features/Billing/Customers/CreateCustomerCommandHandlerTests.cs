using GreenLand.Application.Features.Billing.Customers.Commands.CreateCustomer;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.Customers;

public class CreateCustomerCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    private CreateCustomerCommandHandler CreateHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);

    [Fact]
    public async Task Handle_ValidCommand_CreatesCustomer()
    {
        var command = new CreateCustomerCommand("CUST1", "Acme Corp", "billing@acme.test", 5000m, 30);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var customer = await _fixture.DbContext.Customers.FirstAsync(c => c.Id == result.Value);
        Assert.Equal("CUST1", customer.Code);
        Assert.Equal(5000m, customer.CreditLimit);
        Assert.True(customer.IsActive);
    }

    [Fact]
    public async Task Handle_DuplicateCode_FailsWithConflict()
    {
        _fixture.DbContext.Customers.Add(Customer.Create("CUST1", "Existing", null, 0m, 0));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var command = new CreateCustomerCommand("cust1", "Acme Corp", null, 0m, 30);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Customer.CodeTaken", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
