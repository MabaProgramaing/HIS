using GreenLand.Application.Common.Behaviors;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Inventory.Ledger.Commands.PostInventoryTransaction;
using GreenLand.Application.Features.Inventory.WarehouseTransfers.Commands.CreateWarehouseTransfer;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace GreenLand.Application.Tests.Features.Inventory.WarehouseTransfers;

/// <summary>
/// Confirms CreateWarehouseTransferCommandHandler runs cleanly under TransactionBehavior's real
/// pipeline transaction (the handler must not open its own -- see InventoryCommandsThroughPipelineTests
/// for the ledger-command regression this mirrors), and that both ledger legs land inside that one
/// commit.
/// </summary>
public sealed class CreateWarehouseTransferThroughPipelineTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly ServiceProvider _provider;
    private readonly Guid _itemId;
    private readonly Guid _sourceWarehouseId;
    private readonly Guid _destinationWarehouseId;

    public CreateWarehouseTransferThroughPipelineTests()
    {
        var category = ItemCategory.Create("CAT1", "Category 1");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var item = Item.Create("ITEM1", "Item One", category.Id, uom.Id);
        var source = Warehouse.Create("WH-SRC", "Source Warehouse");
        var destination = Warehouse.Create("WH-DST", "Destination Warehouse");

        _fixture.DbContext.ItemCategories.Add(category);
        _fixture.DbContext.UnitsOfMeasure.Add(uom);
        _fixture.DbContext.Items.Add(item);
        _fixture.DbContext.Warehouses.AddRange(source, destination);
        _fixture.DbContext.SaveChanges();

        _itemId = item.Id;
        _sourceWarehouseId = source.Id;
        _destinationWarehouseId = destination.Id;

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IUnitOfWork>(_fixture.UnitOfWork);
        services.AddSingleton<IApplicationDbContext>(_fixture.DbContext);
        services.AddSingleton<IInventoryConcurrencyLock>(_fixture.ConcurrencyLock);
        services.AddSingleton<ICurrentUserService>(new FakeCurrentUserService());
        services.AddSingleton<IDateTimeProvider>(new FakeDateTimeProvider());
        services.AddSingleton<IDateTimeProvider>(new FakeDateTimeProvider());
        services.AddSingleton<IDocumentNumberGenerator>(_fixture.DocumentNumberGenerator);
        services.AddSingleton(typeof(Microsoft.Extensions.Logging.ILogger<>), typeof(NullLogger<>));
        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssembly(typeof(CreateWarehouseTransferCommand).Assembly);
            cfg.AddOpenBehavior(typeof(TransactionBehavior<,>));
        });

        _provider = services.BuildServiceProvider();
    }

    [Fact]
    public async Task CreateWarehouseTransfer_ThroughPipeline_Succeeds()
    {
        var sender = _provider.GetRequiredService<ISender>();

        await sender.Send(new PostInventoryTransactionCommand(
            InventoryTransactionType.OpeningBalance, _itemId, _sourceWarehouseId, 15m, null, null, null));

        var result = await sender.Send(new CreateWarehouseTransferCommand(
            _sourceWarehouseId, _destinationWarehouseId, null, [new CreateWarehouseTransferLineInput(_itemId, 6m)]));

        Assert.True(result.IsSuccess);

        var legCount = await _fixture.DbContext.InventoryTransactions
            .CountAsync(t => t.Type == InventoryTransactionType.TransferOut || t.Type == InventoryTransactionType.TransferIn);

        Assert.Equal(2, legCount);
    }

    public void Dispose()
    {
        _provider.Dispose();
        _fixture.Dispose();
    }
}
