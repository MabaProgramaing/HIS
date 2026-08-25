using GreenLand.Application.Features.Billing.Suppliers.Commands.CreateSupplier;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.Suppliers;

public class CreateSupplierCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    private CreateSupplierCommandHandler CreateHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);

    [Fact]
    public async Task Handle_ValidCommand_CreatesSupplier()
    {
        var command = new CreateSupplierCommand("SUP1", "Acme Supplies", "ap@acme.test", 45);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var supplier = await _fixture.DbContext.BillingSuppliers.FirstAsync(s => s.Id == result.Value);
        Assert.Equal("SUP1", supplier.Code);
        Assert.Equal(45, supplier.PaymentTermsDays);
        Assert.True(supplier.IsActive);
    }

    [Fact]
    public async Task Handle_DuplicateCode_FailsWithConflict()
    {
        _fixture.DbContext.BillingSuppliers.Add(Supplier.Create("SUP1", "Existing", null, 0));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var command = new CreateSupplierCommand("sup1", "Acme Supplies", null, 30);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Supplier.CodeTaken", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
