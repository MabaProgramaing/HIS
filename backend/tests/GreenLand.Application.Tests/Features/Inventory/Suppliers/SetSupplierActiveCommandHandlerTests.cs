using GreenLand.Application.Features.Inventory.Suppliers.Commands.SetSupplierActive;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Tests.Features.Inventory.Suppliers;

public class SetSupplierActiveCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _supplierId;

    public SetSupplierActiveCommandHandlerTests()
    {
        var supplier = Supplier.Create("SUP1", "Supplier One");

        _fixture.DbContext.Suppliers.Add(supplier);
        _fixture.DbContext.SaveChanges();

        _supplierId = supplier.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Handle_DeactivatingAnActiveSupplier_SetsIsActiveFalse()
    {
        var handler = new SetSupplierActiveCommandHandler(_fixture.UnitOfWork);

        var result = await handler.Handle(new SetSupplierActiveCommand(_supplierId, false), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var supplier = await _fixture.DbContext.Suppliers.FindAsync(_supplierId);
        Assert.False(supplier!.IsActive);
    }

    [Fact]
    public async Task Handle_ReactivatingADeactivatedSupplier_SetsIsActiveTrue()
    {
        var handler = new SetSupplierActiveCommandHandler(_fixture.UnitOfWork);

        await handler.Handle(new SetSupplierActiveCommand(_supplierId, false), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await handler.Handle(new SetSupplierActiveCommand(_supplierId, true), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var supplier = await _fixture.DbContext.Suppliers.FindAsync(_supplierId);
        Assert.True(supplier!.IsActive);
    }

    [Fact]
    public async Task Handle_WithNonExistentSupplier_FailsNotFound()
    {
        var handler = new SetSupplierActiveCommandHandler(_fixture.UnitOfWork);

        var result = await handler.Handle(new SetSupplierActiveCommand(Guid.NewGuid(), false), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Supplier.NotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
