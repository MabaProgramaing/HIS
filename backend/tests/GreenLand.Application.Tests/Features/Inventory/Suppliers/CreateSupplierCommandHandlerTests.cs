using GreenLand.Application.Features.Inventory.Suppliers.Commands.CreateSupplier;
using GreenLand.Application.Tests.TestDoubles;

namespace GreenLand.Application.Tests.Features.Inventory.Suppliers;

public class CreateSupplierCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    private CreateSupplierCommandHandler CreateHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);

    [Fact]
    public async Task Handle_ValidCommand_CreatesSupplier()
    {
        var command = new CreateSupplierCommand("SUP1", "Supplier One", "contact@sup1.com", "12345");

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var supplier = await _fixture.DbContext.Suppliers.FindAsync(result.Value);
        Assert.NotNull(supplier);
        Assert.Equal("SUP1", supplier!.Code);
        Assert.Equal("contact@sup1.com", supplier.ContactEmail);
        Assert.Equal("12345", supplier.ContactPhone);
    }

    [Fact]
    public async Task Handle_WithoutContactInfo_CreatesSupplierWithNulls()
    {
        var command = new CreateSupplierCommand("SUP2", "Supplier Two", null, null);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var supplier = await _fixture.DbContext.Suppliers.FindAsync(result.Value);
        Assert.NotNull(supplier);
        Assert.Null(supplier!.ContactEmail);
        Assert.Null(supplier.ContactPhone);
    }

    [Fact]
    public async Task Handle_WithArabicName_PersistsIt()
    {
        var command = new CreateSupplierCommand("SUP3", "Supplier Three", null, null, " مورد ثلاثة ");

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var supplier = await _fixture.DbContext.Suppliers.FindAsync(result.Value);
        Assert.Equal("مورد ثلاثة", supplier!.ArabicName);
    }

    [Fact]
    public async Task Handle_WithoutArabicName_PersistsNull()
    {
        var command = new CreateSupplierCommand("SUP4", "Supplier Four", null, null);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var supplier = await _fixture.DbContext.Suppliers.FindAsync(result.Value);
        Assert.Null(supplier!.ArabicName);
    }

    [Fact]
    public async Task Handle_DuplicateCode_FailsConflict()
    {
        await CreateHandler().Handle(new CreateSupplierCommand("DUP1", "First", null, null), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new CreateSupplierCommand("DUP1", "Second", null, null), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Supplier.CodeTaken", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_DuplicateCodeDifferentCasing_FailsConflict()
    {
        await CreateHandler().Handle(new CreateSupplierCommand("dup2", "First", null, null), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new CreateSupplierCommand("DUP2", "Second", null, null), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Supplier.CodeTaken", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
