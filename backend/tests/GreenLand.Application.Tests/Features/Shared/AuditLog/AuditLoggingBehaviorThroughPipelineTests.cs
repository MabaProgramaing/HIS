using GreenLand.Application.Common.Behaviors;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Inventory.Ledger.Commands.CorrectTransactionReference;
using GreenLand.Application.Features.Inventory.Ledger.Commands.PostInventoryTransaction;
using GreenLand.Application.Features.Inventory.Ledger.Queries.GetStockBalance;
using GreenLand.Application.Features.Inventory.Warehouses.Commands.CreateWarehouse;
using GreenLand.Application.Features.Inventory.Warehouses.Commands.UpdateWarehouseManager;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace GreenLand.Application.Tests.Features.Shared.AuditLog;

/// <summary>
/// Regression coverage for AuditLoggingBehavior running through the real MediatR pipeline (not just
/// calling the handler directly, which would bypass the behavior entirely). Mirrors the pattern in
/// InventoryCommandsThroughPipelineTests: a ServiceCollection wired with the actual production
/// behaviors (TransactionBehavior then AuditLoggingBehavior, in that registration order) against the
/// SqliteInMemoryFixture, so the audit write genuinely lands inside the same DB transaction as the
/// command it describes.
/// </summary>
public sealed class AuditLoggingBehaviorThroughPipelineTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly ServiceProvider _provider;
    private readonly FakeCurrentUserService _currentUser;
    private readonly Guid _knownUserId = Guid.NewGuid();

    public AuditLoggingBehaviorThroughPipelineTests()
    {
        _currentUser = new FakeCurrentUserService { UserId = _knownUserId };

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IUnitOfWork>(_fixture.UnitOfWork);
        services.AddSingleton<IApplicationDbContext>(_fixture.DbContext);
        services.AddSingleton<IInventoryConcurrencyLock>(_fixture.ConcurrencyLock);
        services.AddSingleton<IDateTimeProvider>(new FakeDateTimeProvider());
        services.AddSingleton<ICurrentUserService>(_currentUser);
        services.AddSingleton(typeof(Microsoft.Extensions.Logging.ILogger<>), typeof(NullLogger<>));
        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssembly(typeof(CreateWarehouseCommand).Assembly);
            cfg.AddOpenBehavior(typeof(TransactionBehavior<,>));
            cfg.AddOpenBehavior(typeof(AuditLoggingBehavior<,>));
        });

        _provider = services.BuildServiceProvider();
    }

    [Fact]
    public async Task MarkedCommand_OnSuccess_WritesExactlyOneAuditLogRowWithCorrectFields()
    {
        var sender = _provider.GetRequiredService<ISender>();

        var result = await sender.Send(new CreateWarehouseCommand("WH-AUDIT-1", "Audit Warehouse One"));

        Assert.True(result.IsSuccess);

        var rows = await _fixture.DbContext.AuditLogs.ToListAsync();

        var row = Assert.Single(rows);
        Assert.Equal(_knownUserId, row.UserId);
        Assert.Equal(_currentUser.Username, row.UserName);
        Assert.Equal(nameof(CreateWarehouseCommand), row.Action);
        Assert.Equal("Warehouse", row.EntityName);
        Assert.Equal(result.Value.ToString(), row.EntityId);
        Assert.False(string.IsNullOrWhiteSpace(row.Summary));
    }

    [Fact]
    public async Task MarkedCommand_OnFailure_WritesZeroAuditLogRows()
    {
        var sender = _provider.GetRequiredService<ISender>();

        var first = await sender.Send(new CreateWarehouseCommand("WH-AUDIT-2", "Audit Warehouse Two"));
        Assert.True(first.IsSuccess);

        // Duplicate code -> CreateWarehouseCommandHandler returns Result.Failure<Guid>(Conflict), no exception thrown.
        var second = await sender.Send(new CreateWarehouseCommand("WH-AUDIT-2", "Audit Warehouse Two Duplicate"));
        Assert.False(second.IsSuccess);

        var rows = await _fixture.DbContext.AuditLogs.ToListAsync();

        // Exactly one row total: the first (successful) command, none for the second (failed) one.
        Assert.Single(rows);
    }

    [Fact]
    public async Task UnmarkedQuery_WritesZeroAuditLogRows()
    {
        var category = ItemCategory.Create("CAT-AUDIT", "Audit Category");
        var uom = UnitOfMeasure.Create("EA-AUDIT", "Each");
        var item = Item.Create("ITEM-AUDIT", "Audit Item", category.Id, uom.Id);
        var warehouse = Warehouse.Create("WH-AUDIT-3", "Audit Warehouse Three");

        _fixture.DbContext.ItemCategories.Add(category);
        _fixture.DbContext.UnitsOfMeasure.Add(uom);
        _fixture.DbContext.Items.Add(item);
        _fixture.DbContext.Warehouses.Add(warehouse);
        await _fixture.DbContext.SaveChangesAsync();

        var sender = _provider.GetRequiredService<ISender>();

        var result = await sender.Send(new GetStockBalanceQuery(item.Id, warehouse.Id));

        Assert.True(result.IsSuccess);

        var rows = await _fixture.DbContext.AuditLogs.ToListAsync();
        Assert.Empty(rows);
    }

    [Fact]
    public async Task UpdateWarehouseManagerCommand_OnSuccess_WritesAuditLogRow()
    {
        var warehouse = Warehouse.Create("WH-AUDIT-MGR", "Audit Manager Warehouse");
        _fixture.DbContext.Warehouses.Add(warehouse);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var sender = _provider.GetRequiredService<ISender>();

        var result = await sender.Send(new UpdateWarehouseManagerCommand(warehouse.Id, "New Manager", "new@example.com"));

        Assert.True(result.IsSuccess);

        var rows = await _fixture.DbContext.AuditLogs.ToListAsync();
        var row = Assert.Single(rows);
        Assert.Equal(nameof(UpdateWarehouseManagerCommand), row.Action);
        Assert.Equal("Warehouse", row.EntityName);
        Assert.Equal(warehouse.Id.ToString(), row.EntityId);
    }

    [Fact]
    public async Task CorrectTransactionReferenceCommand_OnSuccess_WritesAuditLogRow()
    {
        var category = ItemCategory.Create("CAT-AUDIT-2", "Audit Category Two");
        var uom = UnitOfMeasure.Create("EA-AUDIT-2", "Each");
        var item = Item.Create("ITEM-AUDIT-2", "Audit Item Two", category.Id, uom.Id);
        var warehouse = Warehouse.Create("WH-AUDIT-4", "Audit Warehouse Four");

        _fixture.DbContext.ItemCategories.Add(category);
        _fixture.DbContext.UnitsOfMeasure.Add(uom);
        _fixture.DbContext.Items.Add(item);
        _fixture.DbContext.Warehouses.Add(warehouse);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var sender = _provider.GetRequiredService<ISender>();

        var postResult = await sender.Send(
            new PostInventoryTransactionCommand(InventoryTransactionType.Receipt, item.Id, warehouse.Id, 5m, null, "REQ-TYPO", null));
        Assert.True(postResult.IsSuccess);

        var correctResult = await sender.Send(
            new CorrectTransactionReferenceCommand(postResult.Value, "REQ-CORRECT", null));
        Assert.True(correctResult.IsSuccess);

        var rows = await _fixture.DbContext.AuditLogs
            .Where(r => r.Action == nameof(CorrectTransactionReferenceCommand))
            .ToListAsync();

        var row = Assert.Single(rows);
        Assert.Equal("InventoryTransaction", row.EntityName);
        Assert.Equal(postResult.Value.ToString(), row.EntityId);
    }

    public void Dispose()
    {
        _provider.Dispose();
        _fixture.Dispose();
    }
}
