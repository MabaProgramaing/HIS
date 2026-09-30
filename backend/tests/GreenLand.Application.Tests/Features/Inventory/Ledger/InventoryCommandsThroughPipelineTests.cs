using GreenLand.Application.Common.Behaviors;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Inventory.Ledger.Commands.PostInventoryTransaction;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace GreenLand.Application.Tests.Features.Inventory.Ledger;

/// <summary>
/// Regression coverage for the inventory commands running through the production MediatR pipeline.
/// TransactionBehavior (added with the EMR module) wraps every command in a DB transaction; the
/// inventory handlers predate it and managed their own. Calling BeginTransaction inside the
/// pipeline's already-open transaction throws, so every ledger post / reversal / goods receipt
/// 500'd -- direct handler tests never caught it because they bypass the pipeline.
/// </summary>
public sealed class InventoryCommandsThroughPipelineTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly ServiceProvider _provider;
    private readonly Guid _itemId;
    private readonly Guid _warehouseId;

    public InventoryCommandsThroughPipelineTests()
    {
        var category = ItemCategory.Create("CAT1", "Category 1");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var item = Item.Create("ITEM1", "Item One", category.Id, uom.Id);
        var warehouse = Warehouse.Create("WH1", "Warehouse One");

        _fixture.DbContext.ItemCategories.Add(category);
        _fixture.DbContext.UnitsOfMeasure.Add(uom);
        _fixture.DbContext.Items.Add(item);
        _fixture.DbContext.Warehouses.Add(warehouse);
        _fixture.DbContext.SaveChanges();

        _itemId = item.Id;
        _warehouseId = warehouse.Id;

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IUnitOfWork>(_fixture.UnitOfWork);
        services.AddSingleton<IApplicationDbContext>(_fixture.DbContext);
        services.AddSingleton<IInventoryConcurrencyLock>(_fixture.ConcurrencyLock);
        services.AddSingleton<ICurrentUserService>(new FakeCurrentUserService());
        services.AddSingleton<IDateTimeProvider>(new FakeDateTimeProvider());
        services.AddSingleton(typeof(Microsoft.Extensions.Logging.ILogger<>), typeof(NullLogger<>));
        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssembly(typeof(PostInventoryTransactionCommand).Assembly);
            cfg.AddOpenBehavior(typeof(TransactionBehavior<,>));
        });

        _provider = services.BuildServiceProvider();
    }

    [Fact]
    public async Task PostInventoryTransaction_ThroughPipeline_Succeeds()
    {
        var sender = _provider.GetRequiredService<ISender>();

        var result = await sender.Send(
            new PostInventoryTransactionCommand(InventoryTransactionType.Receipt, _itemId, _warehouseId, 10m, null, "PO-1", null));

        Assert.True(result.IsSuccess);

        var stored = await _fixture.DbContext.InventoryTransactions
            .SingleAsync(t => t.ItemId == _itemId && t.WarehouseId == _warehouseId);

        Assert.Equal(10m, stored.Quantity);
    }

    public void Dispose()
    {
        _provider.Dispose();
        _fixture.Dispose();
    }
}
