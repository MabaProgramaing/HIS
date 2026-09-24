using GreenLand.Application.Common.Behaviors;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.InventoryAdjustments;
using GreenLand.Application.Features.Inventory.PurchaseOrders.Commands.ApprovePurchaseOrder;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Inventory;

/// <summary>
/// What the activity log says for the two writes an auditor asks about first (HIS-045): approving a
/// purchase order, and posting an adjustment. Through the real behaviour, so the summary is the one
/// read after the handler ran -- the order's net total and supplier, the adjustment's value impact --
/// not a restatement of the request.
/// </summary>
public class InventoryAuditSummaryTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new() { UserId = Guid.NewGuid() };

    private readonly Guid _itemId;
    private readonly Guid _warehouseId;
    private readonly Guid _supplierId;

    public InventoryAuditSummaryTests()
    {
        var category = ItemCategory.Create("CAT", "Category");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var item = Item.Create("ITM", "Item", category.Id, uom.Id);
        var warehouse = Warehouse.Create("WH", "Warehouse");
        var supplier = Supplier.Create("ACME", "Acme Medical Supplies");

        _fixture.DbContext.AddRange(category, uom, item, warehouse, supplier);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _itemId = item.Id;
        _warehouseId = warehouse.Id;
        _supplierId = supplier.Id;
    }

    /// <summary>The audit behaviour around the real handler, exactly as the pipeline runs it.</summary>
    private async Task<TResponse> AuditedAsync<TRequest, TResponse>(TRequest request, IRequestHandler<TRequest, TResponse> handler)
        where TRequest : IRequest<TResponse>
        where TResponse : Result
    {
        var behavior = new AuditLoggingBehavior<TRequest, TResponse>(_fixture.DbContext, _currentUser);
        var response = await behavior.Handle(request, ct => handler.Handle(request, ct), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();
        return response;
    }

    [Fact]
    public async Task ApprovingAPurchaseOrder_LogsTheNetTotalAndTheSupplier()
    {
        var po = PurchaseOrder.Create("PO-AUDIT-1", _supplierId, _warehouseId);
        po.AddLine(_itemId, 10m, unitCost: 12.5m);
        po.AddLine(_itemId, 4m, unitCost: 3m);
        po.Submit();
        _fixture.DbContext.PurchaseOrders.Add(po);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await AuditedAsync(new ApprovePurchaseOrderCommand(po.Id), new ApprovePurchaseOrderCommandHandler(
                _fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider(), new FakeCurrentUserService { UserId = Guid.NewGuid() }));

        Assert.True(result.IsSuccess);
        var row = Assert.Single(await _fixture.DbContext.AuditLogs.ToListAsync());
        Assert.Equal(nameof(ApprovePurchaseOrderCommand), row.Action);
        Assert.Equal("PurchaseOrder", row.EntityName);
        Assert.Equal(po.Id.ToString(), row.EntityId);
        // 10 × 12.50 + 4 × 3 = 137.00, no tax or discount on this order.
        Assert.Contains("PO-AUDIT-1", row.Summary);
        Assert.Contains("137.00", row.Summary);
        Assert.Contains("Acme Medical Supplies", row.Summary);
        Assert.Contains("2 line(s)", row.Summary);
    }

    [Fact]
    public async Task PostingAnAdjustment_LogsTheQuantityAndValueImpact()
    {
        var created = await AuditedAsync(
            new CreateInventoryAdjustmentCommand(_warehouseId, "Count variance",
                [new CreateInventoryAdjustmentLineInput(_itemId, null, null, StockStatus.Available, 100m, 90m, "COUNT_VARIANCE", -125m, null)]),
            new CreateInventoryAdjustmentCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _fixture.DocumentNumberGenerator));
        Assert.True(created.IsSuccess);
        var id = created.Value;

        Assert.True((await AuditedAsync(new ProposeInventoryAdjustmentCommand(id), new ProposeInventoryAdjustmentCommandHandler(_fixture.UnitOfWork, _fixture.DbContext))).IsSuccess);
        Assert.True((await AuditedAsync(new AuthorizeInventoryAdjustmentCommand(id), new AuthorizeInventoryAdjustmentCommandHandler(_fixture.UnitOfWork, _fixture.DbContext))).IsSuccess);
        var posted = await AuditedAsync(
            new PostInventoryAdjustmentCommand(id),
            new PostInventoryAdjustmentCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _fixture.ConcurrencyLock, new FakeDateTimeProvider()));
        Assert.True(posted.IsSuccess);

        var rows = (await _fixture.DbContext.AuditLogs.ToListAsync()).OrderBy(r => r.OccurredAtUtc).ThenBy(r => r.Id).ToList();

        // Every step of the chain left a row -- create, propose, authorize, post -- which none of them did before.
        Assert.Equal(
            [nameof(CreateInventoryAdjustmentCommand), nameof(ProposeInventoryAdjustmentCommand), nameof(AuthorizeInventoryAdjustmentCommand), nameof(PostInventoryAdjustmentCommand)],
            rows.Select(r => r.Action));
        Assert.All(rows, r => Assert.Equal(id.ToString(), r.EntityId));

        var post = rows[^1];
        Assert.Contains("1 line(s)", post.Summary);
        Assert.Contains("net quantity -10", post.Summary);
        Assert.Contains("value impact -125.00", post.Summary);
    }

    public void Dispose() => _fixture.Dispose();
}
