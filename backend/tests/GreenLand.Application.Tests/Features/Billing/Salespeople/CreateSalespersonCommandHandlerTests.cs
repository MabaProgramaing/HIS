using GreenLand.Application.Features.Billing.Salespeople.Commands.CreateSalesperson;
using GreenLand.Application.Tests.TestDoubles;

namespace GreenLand.Application.Tests.Features.Billing.Salespeople;

public class CreateSalespersonCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    private CreateSalespersonCommandHandler CreateHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);

    [Fact]
    public async Task Handle_ValidCommand_CreatesActiveSalesperson()
    {
        var command = new CreateSalespersonCommand("SP1", "Jane Rep", "jane@example.com", 5m);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);
        var salesperson = _fixture.DbContext.Salespeople.Single(s => s.Id == result.Value);
        Assert.Equal("SP1", salesperson.Code);
        Assert.Equal(5m, salesperson.CommissionPercentage);
        Assert.True(salesperson.IsActive);
    }

    [Fact]
    public async Task Handle_DuplicateCode_Fails()
    {
        await CreateHandler().Handle(new CreateSalespersonCommand("SP1", "Jane Rep", null, 5m), CancellationToken.None);

        var result = await CreateHandler().Handle(new CreateSalespersonCommand("sp1", "John Rep", null, 5m), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Salesperson.CodeTaken", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_CommissionPercentageOver100_Fails()
    {
        var command = new CreateSalespersonCommand("SP1", "Jane Rep", null, 150m);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Salesperson.Invalid", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
