using GreenLand.Application.Features.Inventory.ItemUnitConversions;
using GreenLand.Application.Features.Inventory.SupplierItems;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Inventory.SupplierItems;

/// <summary>
/// Spec §7.2 / §35 (P50): the supplier-item catalog is unique per (supplier, item); item unit
/// conversions do the pack-size math and are frozen once the item has stock transactions.
/// </summary>
public class SupplierItemAndUnitConversionTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _itemId;
    private readonly Guid _supplierId;
    private readonly Guid _baseUomId;
    private readonly Guid _caseUomId;

    public SupplierItemAndUnitConversionTests()
    {
        var category = ItemCategory.Create("CAT", "Category");
        var each = UnitOfMeasure.Create("EA", "Each");
        var box = UnitOfMeasure.Create("CS", "Case");
        var item = Item.Create("ITM", "Item", category.Id, each.Id);
        var supplier = Supplier.Create("SUP", "Supplier");
        _fixture.DbContext.AddRange(category, each, box, item, supplier);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
        _itemId = item.Id;
        _supplierId = supplier.Id;
        _baseUomId = each.Id;
        _caseUomId = box.Id;
    }

    private CreateSupplierItemCommandHandler SupplierItemHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);

    private CreateItemUnitConversionCommandHandler ConversionHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);

    [Fact]
    public async Task CreatingTheSameSupplierItemTwice_IsRejected()
    {
        var first = await SupplierItemHandler().Handle(
            new CreateSupplierItemCommand(_supplierId, _itemId, "PN-1", PackSize: 24m), CancellationToken.None);
        Assert.True(first.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var second = await SupplierItemHandler().Handle(
            new CreateSupplierItemCommand(_supplierId, _itemId), CancellationToken.None);
        Assert.True(second.IsFailure);
        Assert.Equal("SupplierItem.Duplicate", second.FirstError.Code);
    }

    [Fact]
    public async Task UnitConversion_ConvertsCasesToBaseUnitsExactly()
    {
        var result = await ConversionHandler().Handle(
            new CreateItemUnitConversionCommand(
                _itemId, _caseUomId, _baseUomId, 24m, UnitConversionType.Purchase,
                DateOnly.FromDateTime(DateTime.UtcNow)),
            CancellationToken.None);
        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var conversion = await _fixture.DbContext.ItemUnitConversions.SingleAsync();
        Assert.Equal(120m, conversion.Convert(5m)); // 5 cases -> 120 each
    }

    [Fact]
    public async Task DeactivatingAConversion_IsBlockedOnceTheItemHasStockTransactions()
    {
        var created = await ConversionHandler().Handle(
            new CreateItemUnitConversionCommand(
                _itemId, _caseUomId, _baseUomId, 24m, UnitConversionType.Purchase,
                DateOnly.FromDateTime(DateTime.UtcNow)),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var warehouse = Warehouse.Create("WH", "Warehouse");
        _fixture.DbContext.Warehouses.Add(warehouse);
        _fixture.DbContext.InventoryTransactions.Add(InventoryTransaction.Create(
            InventoryTransactionType.OpeningBalance, _itemId, warehouse.Id, 10m, null, null, null));
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var deactivate = await new DeactivateItemUnitConversionCommandHandler(_fixture.UnitOfWork, _fixture.DbContext)
            .Handle(new DeactivateItemUnitConversionCommand(created.Value), CancellationToken.None);

        Assert.True(deactivate.IsFailure);
        Assert.Equal("ItemUnitConversion.Locked", deactivate.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
