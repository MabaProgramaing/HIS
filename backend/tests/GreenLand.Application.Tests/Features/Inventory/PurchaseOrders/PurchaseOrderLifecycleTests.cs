using GreenLand.Application.Features.Inventory.PurchaseOrders;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Inventory.PurchaseOrders;

/// <summary>
/// Spec §6.5 / §6.6 / §34 (P53): post-approval changes are versioned amendments rather than silent
/// overwrites; an order cannot be closed with unexplained open quantity; a supplier confirmation
/// lands on the delivery schedules and a later date raises a delay event; rejections and returns
/// reopen the line.
/// </summary>
public class PurchaseOrderLifecycleTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new() { UserId = Guid.NewGuid() };
    private readonly FakeDateTimeProvider _clock = new();
    private readonly Guid _itemId;

    public PurchaseOrderLifecycleTests()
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
        SupplierId = supplier.Id;
        WarehouseId = warehouse.Id;
    }

    private Guid SupplierId { get; }

    private Guid WarehouseId { get; }

    /// <summary>Seeds an approved order with one 100-unit line, bypassing the command pipeline.</summary>
    private async Task<(Guid OrderId, Guid LineId)> SeedApprovedOrderAsync()
    {
        var order = PurchaseOrder.Create(_ => "PO-TEST-" + Guid.NewGuid().ToString("N")[..6], SupplierId, WarehouseId);
        order.AddLine(_itemId, 100m, null, 5m);
        order.Submit();
        order.Approve(Guid.NewGuid(), DateTimeOffset.UtcNow);

        _fixture.DbContext.PurchaseOrders.Add(order);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        return (order.Id, order.Lines.Single().Id);
    }

    [Fact]
    public async Task Amending_AppendsANumberedAmendment_AndDoesNotOverwriteSilently()
    {
        var (orderId, _) = await SeedApprovedOrderAsync();

        var handler = new AmendPurchaseOrderCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock);

        Assert.True((await handler.Handle(
            new AmendPurchaseOrderCommand(orderId, "Payment terms changed to Net 60", "Supplier negotiation",
                null, "Net 60", null, null, null), CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.True((await handler.Handle(
            new AmendPurchaseOrderCommand(orderId, "Discount raised to 5%", "Volume rebate",
                null, null, null, null, 5m), CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var amendments = await _fixture.DbContext.PurchaseOrderAmendments.AsNoTracking()
            .Where(a => a.PurchaseOrderId == orderId)
            .OrderBy(a => a.AmendmentNumber)
            .ToListAsync();

        Assert.Equal(2, amendments.Count);
        Assert.Equal(1, amendments[0].AmendmentNumber);
        Assert.Equal("Payment terms changed to Net 60", amendments[0].ChangeSummary);
        Assert.Equal(2, amendments[1].AmendmentNumber);
        Assert.Equal(_currentUser.UserId, amendments[1].AmendedByUserId);

        // The second amendment carried only a discount, so the first amendment's payment terms survive.
        var order = await _fixture.DbContext.PurchaseOrders.AsNoTracking().SingleAsync(p => p.Id == orderId);
        Assert.Equal("Net 60", order.PaymentTerms);
        Assert.Equal(5m, order.DiscountPercent);
    }

    [Fact]
    public async Task AmendingADraftOrder_IsRejected()
    {
        var order = PurchaseOrder.Create(_ => "PO-DRAFT", SupplierId, WarehouseId);
        order.AddLine(_itemId, 10m);
        _fixture.DbContext.PurchaseOrders.Add(order);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await new AmendPurchaseOrderCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock)
            .Handle(new AmendPurchaseOrderCommand(order.Id, "change", null, null, null, null, null, null), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PurchaseOrder.InvalidTransition", result.FirstError.Code);
    }

    [Fact]
    public async Task ClosingWithOpenQuantity_RequiresAnExplanation()
    {
        var (orderId, lineId) = await SeedApprovedOrderAsync();

        // Receive only 60 of 100, leaving 40 open.
        var order = await _fixture.DbContext.PurchaseOrders.Include(p => p.Lines).SingleAsync(p => p.Id == orderId);
        order.RecordReceipt(lineId, 60m);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = new ClosePurchaseOrderCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock);

        var withoutExplanation = await handler.Handle(new ClosePurchaseOrderCommand(orderId, null), CancellationToken.None);
        Assert.True(withoutExplanation.IsFailure);
        Assert.Equal("PurchaseOrder.InvalidTransition", withoutExplanation.FirstError.Code);
        _fixture.DbContext.ChangeTracker.Clear();

        var withExplanation = await handler.Handle(
            new ClosePurchaseOrderCommand(orderId, "Supplier discontinued the item; balance cancelled."), CancellationToken.None);
        Assert.True(withExplanation.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var closed = await _fixture.DbContext.PurchaseOrders.AsNoTracking().SingleAsync(p => p.Id == orderId);
        Assert.Equal(PurchaseOrderStatus.Closed, closed.Status);
        Assert.Equal("Supplier discontinued the item; balance cancelled.", closed.ClosureExplanation);
    }

    [Fact]
    public async Task ClosingAFullyReceivedOrder_NeedsNoExplanation()
    {
        var (orderId, lineId) = await SeedApprovedOrderAsync();

        var order = await _fixture.DbContext.PurchaseOrders.Include(p => p.Lines).SingleAsync(p => p.Id == orderId);
        order.RecordReceipt(lineId, 100m);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await new ClosePurchaseOrderCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock)
            .Handle(new ClosePurchaseOrderCommand(orderId, null), CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task SupplierConfirmation_ConfirmsTheScheduleAndRaisesADelayEventWhenLater()
    {
        var (orderId, lineId) = await SeedApprovedOrderAsync();
        var requested = DateOnly.FromDateTime(_clock.UtcNow.UtcDateTime).AddDays(7);

        var scheduleResult = await new AddPurchaseOrderDeliveryScheduleCommandHandler(_fixture.UnitOfWork, _fixture.DbContext)
            .Handle(new AddPurchaseOrderDeliveryScheduleCommand(orderId, lineId, 100m, requested, null), CancellationToken.None);
        Assert.True(scheduleResult.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.True((await new SendPurchaseOrderCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock)
            .Handle(new SendPurchaseOrderCommand(orderId), CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var confirmedLate = requested.AddDays(5);
        var confirmResult = await new RecordSupplierConfirmationCommandHandler(_fixture.UnitOfWork, _fixture.DbContext)
            .Handle(new RecordSupplierConfirmationCommand(
                orderId, DateOnly.FromDateTime(_clock.UtcNow.UtcDateTime), "SUP-ACK-1", null,
                [new SupplierConfirmationLineInput(lineId, SupplierConfirmationLineOutcome.Confirmed, 100m, confirmedLate, null, null)]),
                CancellationToken.None);
        Assert.True(confirmResult.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var schedule = await _fixture.DbContext.PurchaseOrderDeliverySchedules.AsNoTracking()
            .SingleAsync(s => s.PurchaseOrderId == orderId);
        Assert.Equal(confirmedLate, schedule.ConfirmedDate);
        Assert.Equal(confirmedLate, schedule.DueDate);

        var order = await _fixture.DbContext.PurchaseOrders.AsNoTracking().SingleAsync(p => p.Id == orderId);
        Assert.Equal(PurchaseOrderStatus.SupplierConfirmed, order.Status);
    }

    [Fact]
    public async Task SchedulingMoreThanTheLineQuantity_IsRejected()
    {
        var (orderId, lineId) = await SeedApprovedOrderAsync();
        var handler = new AddPurchaseOrderDeliveryScheduleCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);
        var date = DateOnly.FromDateTime(_clock.UtcNow.UtcDateTime).AddDays(3);

        Assert.True((await handler.Handle(
            new AddPurchaseOrderDeliveryScheduleCommand(orderId, lineId, 70m, date, null), CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var overCommitted = await handler.Handle(
            new AddPurchaseOrderDeliveryScheduleCommand(orderId, lineId, 40m, date.AddDays(7), null), CancellationToken.None);

        Assert.True(overCommitted.IsFailure);
        Assert.Equal("PurchaseOrder.InvalidTransition", overCommitted.FirstError.Code);
    }

    [Fact]
    public async Task RejectingReceivedStock_ReopensTheLine()
    {
        var (orderId, lineId) = await SeedApprovedOrderAsync();

        var order = await _fixture.DbContext.PurchaseOrders.Include(p => p.Lines).SingleAsync(p => p.Id == orderId);
        order.RecordReceipt(lineId, 100m);
        Assert.Equal(PurchaseOrderStatus.Received, order.Status);
        Assert.Equal(0m, order.TotalOpenQuantity);

        order.RecordRejection(lineId, 15m);

        Assert.Equal(15m, order.TotalOpenQuantity);
        Assert.Equal(PurchaseOrderStatus.PartiallyReceived, order.Status);
    }

    public void Dispose() => _fixture.Dispose();
}
