using GreenLand.Application.Features.Inventory.Disposals;
using GreenLand.Application.Features.Inventory.PurchaseOrders.Commands.ApprovePurchaseOrder;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Inventory;

/// <summary>
/// The two approvals HIS-180 closed: who approved a purchase order, and who authorized a destruction.
///
/// <para>
/// <b>Why behavioural tests as well as the reflection guard.</b>
/// <c>ApproverIdentityCoverageTests.EveryApproveCommand_RecordsWhoApproved_…</c> asks whether a handler
/// <em>takes</em> <c>ICurrentUserService</c>, because that is the most a reflection guard can see. A
/// constructor parameter is evidence of a dependency, not of a call. These read the stored approver back,
/// for <b>two different callers</b>, so a handler storing a constant — or storing nothing — fails.
/// </para>
/// </summary>
public class ApprovalAttributionTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeDateTimeProvider _clock = new();

    private readonly Guid _itemId;
    private readonly Guid _supplierId;
    private readonly Guid _warehouseId;
    private readonly Guid _uomId;

    public ApprovalAttributionTests()
    {
        var category = ItemCategory.Create("CAT", "Category");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var item = Item.Create("ITM", "Item", category.Id, uom.Id);
        var supplier = Supplier.Create("SUP", "Supplier");
        var warehouse = Warehouse.Create("WH", "Warehouse");

        _fixture.DbContext.AddRange(category, uom, item, supplier, warehouse);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _itemId = item.Id;
        _uomId = uom.Id;
        _supplierId = supplier.Id;
        _warehouseId = warehouse.Id;
    }

    // ---- Purchase orders --------------------------------------------------------------------------

    private ApprovePurchaseOrderCommandHandler PurchaseOrderHandlerFor(Guid? callerUserId) =>
        new(_fixture.DbContext, _fixture.UnitOfWork, _clock, new FakeCurrentUserService { UserId = callerUserId });

    private async Task<Guid> SeedSubmittedOrderAsync()
    {
        var order = PurchaseOrder.Create(_ => "PO-" + Guid.NewGuid().ToString("N")[..8], _supplierId, _warehouseId);
        order.AddLine(_itemId, 10m, null, 5m);
        order.Submit();

        _fixture.DbContext.PurchaseOrders.Add(order);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        return order.Id;
    }

    private async Task<PurchaseOrder> ReadOrderAsync(Guid id)
    {
        _fixture.DbContext.ChangeTracker.Clear();
        return await _fixture.DbContext.PurchaseOrders.AsNoTracking().FirstAsync(p => p.Id == id);
    }

    [Fact]
    public async Task ApprovingAPurchaseOrder_RecordsTheCaller_AndTwoCallersAreRecordedDifferently()
    {
        // Approving a purchase order commits money to a supplier. Before HIS-180 the only trace of who did
        // it was AuditableEntity.LastModifiedBy -- a username, overwritten by the next edit to the row.
        var firstCaller = Guid.NewGuid();
        var secondCaller = Guid.NewGuid();

        var firstOrderId = await SeedSubmittedOrderAsync();
        var secondOrderId = await SeedSubmittedOrderAsync();

        Assert.True((await PurchaseOrderHandlerFor(firstCaller)
            .Handle(new ApprovePurchaseOrderCommand(firstOrderId), CancellationToken.None)).IsSuccess);

        Assert.True((await PurchaseOrderHandlerFor(secondCaller)
            .Handle(new ApprovePurchaseOrderCommand(secondOrderId), CancellationToken.None)).IsSuccess);

        var first = await ReadOrderAsync(firstOrderId);
        var second = await ReadOrderAsync(secondOrderId);

        Assert.Equal(firstCaller, first.ApprovedByUserId);
        Assert.Equal(secondCaller, second.ApprovedByUserId);
        Assert.NotEqual(first.ApprovedByUserId, second.ApprovedByUserId);

        Assert.Equal(PurchaseOrderStatus.Approved, first.Status);
        Assert.NotNull(first.ApprovedAt);
    }

    [Fact]
    public async Task ApprovingAPurchaseOrder_WithNoAuthenticatedCaller_IsRefused_AndTheOrderStaysSubmitted()
    {
        // The entity's Approve takes a Guid? because the workflow-replay path may genuinely have no human
        // actor. That nullability must not become a way for the interactive path to approve anonymously.
        var orderId = await SeedSubmittedOrderAsync();

        var result = await PurchaseOrderHandlerFor(null)
            .Handle(new ApprovePurchaseOrderCommand(orderId), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PurchaseOrder.ApproverUnknown", result.FirstError.Code);

        var order = await ReadOrderAsync(orderId);
        Assert.Equal(PurchaseOrderStatus.Submitted, order.Status);
        Assert.Null(order.ApprovedByUserId);
    }

    // ---- Disposals -------------------------------------------------------------------------------

    private ApproveDisposalRequestCommandHandler DisposalHandlerFor(Guid? callerUserId) =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _clock, new FakeCurrentUserService { UserId = callerUserId });

    private async Task<Guid> SeedSubmittedDisposalAsync(Guid requestedByUserId)
    {
        var request = DisposalRequest.Create(
            _ => "DSP-" + Guid.NewGuid().ToString("N")[..8], _itemId, 1m, _uomId, _warehouseId,
            DisposalReason.Expired, DisposalMethod.Incineration, "Expired stock", _clock.UtcNow,
            requestedByUserId: requestedByUserId);

        request.Submit();

        _fixture.DbContext.DisposalRequests.Add(request);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        return request.Id;
    }

    private async Task<DisposalRequest> ReadDisposalAsync(Guid id)
    {
        _fixture.DbContext.ChangeTracker.Clear();
        return await _fixture.DbContext.DisposalRequests.AsNoTracking().FirstAsync(d => d.Id == id);
    }

    [Fact]
    public async Task AuthorizingADisposal_RecordsTheCaller_AndTwoCallersAreRecordedDifferently()
    {
        // This one was already assigning the approver from the caller before HIS-180 -- it was in the
        // census's "no approver" group because the COMMAND carries no approver field, which is the right
        // shape rather than the defect. The test is here so that stays true.
        var requester = Guid.NewGuid();
        var firstCaller = Guid.NewGuid();
        var secondCaller = Guid.NewGuid();

        var firstId = await SeedSubmittedDisposalAsync(requester);
        var secondId = await SeedSubmittedDisposalAsync(requester);

        Assert.True((await DisposalHandlerFor(firstCaller)
            .Handle(new ApproveDisposalRequestCommand(firstId), CancellationToken.None)).IsSuccess);

        Assert.True((await DisposalHandlerFor(secondCaller)
            .Handle(new ApproveDisposalRequestCommand(secondId), CancellationToken.None)).IsSuccess);

        var first = await ReadDisposalAsync(firstId);
        var second = await ReadDisposalAsync(secondId);

        Assert.Equal(firstCaller, first.ApprovedByUserId);
        Assert.Equal(secondCaller, second.ApprovedByUserId);
        Assert.NotEqual(first.ApprovedByUserId, second.ApprovedByUserId);

        Assert.Equal(DisposalRequestStatus.Approved, first.Status);
    }

    [Fact]
    public async Task AuthorizingADisposal_WithNoAuthenticatedCaller_IsRefused_BecauseDestructionIsIrreversible()
    {
        // The gap HIS-180 actually closed here: DisposalRequest.Approve accepts a Guid?, so passing
        // currentUser.UserId straight through authorized an irreversible destruction with nobody recorded.
        var disposalId = await SeedSubmittedDisposalAsync(Guid.NewGuid());

        var result = await DisposalHandlerFor(null)
            .Handle(new ApproveDisposalRequestCommand(disposalId), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Disposal.ApproverUnknown", result.FirstError.Code);

        var disposal = await ReadDisposalAsync(disposalId);
        Assert.Equal(DisposalRequestStatus.Submitted, disposal.Status);
        Assert.Null(disposal.ApprovedByUserId);
    }

    public void Dispose() => _fixture.Dispose();
}
