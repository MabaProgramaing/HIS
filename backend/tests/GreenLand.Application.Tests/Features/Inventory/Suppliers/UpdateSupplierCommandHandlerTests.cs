using GreenLand.Application.Features.Inventory.Suppliers.Commands.UpdateSupplier;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Tests.Features.Inventory.Suppliers;

public class UpdateSupplierCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _supplierId;

    public UpdateSupplierCommandHandlerTests()
    {
        var supplier = Supplier.Create("SUP1", "Original Name", "old@sup1.com", "111");

        _fixture.DbContext.Suppliers.Add(supplier);
        _fixture.DbContext.SaveChanges();

        _supplierId = supplier.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private UpdateSupplierCommandHandler CreateHandler() => new(_fixture.UnitOfWork);

    [Fact]
    public async Task Handle_ValidCommand_UpdatesNameAndContactInfoButNotCode()
    {
        var command = new UpdateSupplierCommand(_supplierId, "New Name", "new@sup1.com", "222");

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var supplier = await _fixture.DbContext.Suppliers.FindAsync(_supplierId);
        Assert.NotNull(supplier);
        Assert.Equal("SUP1", supplier!.Code);
        Assert.Equal("New Name", supplier.Name);
        Assert.Equal("new@sup1.com", supplier.ContactEmail);
        Assert.Equal("222", supplier.ContactPhone);
    }

    [Fact]
    public async Task Handle_ClearingContactInfo_UpdatesToNull()
    {
        var command = new UpdateSupplierCommand(_supplierId, "New Name", null, null);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var supplier = await _fixture.DbContext.Suppliers.FindAsync(_supplierId);
        Assert.NotNull(supplier);
        Assert.Null(supplier!.ContactEmail);
        Assert.Null(supplier.ContactPhone);
    }

    [Fact]
    public async Task Handle_WithArabicName_PersistsIt()
    {
        var command = new UpdateSupplierCommand(_supplierId, "New Name", null, null, " اسم عربي ");

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var supplier = await _fixture.DbContext.Suppliers.FindAsync(_supplierId);
        Assert.Equal("اسم عربي", supplier!.ArabicName);
    }

    [Fact]
    public async Task Handle_OmittingArabicName_ClearsIt()
    {
        var supplier = await _fixture.DbContext.Suppliers.FindAsync(_supplierId);
        supplier!.Update("Original Name", null, null, "اسم عربي");
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var command = new UpdateSupplierCommand(_supplierId, "Original Name", null, null);
        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var updated = await _fixture.DbContext.Suppliers.FindAsync(_supplierId);
        Assert.Null(updated!.ArabicName);
    }

    [Fact]
    public async Task Handle_NonExistentSupplier_FailsNotFound()
    {
        var command = new UpdateSupplierCommand(Guid.NewGuid(), "Name", null, null);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Supplier.NotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
