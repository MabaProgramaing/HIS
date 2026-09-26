using GreenLand.Application.Features.Inventory.SupplierPerformance;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Inventory.SupplierPerformance;

/// <summary>
/// Covers what a scorecard has to get right (spec §28): the difference between "no deliveries" and
/// "no deliveries on time", and the fact that a supplier can be strong on one measure and weak on
/// another so the components stay visible beside the composite.
/// </summary>
public class SupplierScorecardTests : IAsyncLifetime
{
    private readonly PostgresFixture _fixture = new();

    private readonly Guid _supplierId;
    private readonly Guid _warehouseId;
    private readonly Guid _itemId;

    public SupplierScorecardTests()
    {
        var category = ItemCategory.Create("CAT1", "Category 1");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var item = Item.Create("ITEM1", "Item One", category.Id, uom.Id);
        var warehouse = Warehouse.Create("WH1", "Warehouse One");
        var supplier = Supplier.Create("SUP1", "Supplier One");

        _fixture.DbContext.ItemCategories.Add(category);
        _fixture.DbContext.UnitsOfMeasure.Add(uom);
        _fixture.DbContext.Items.Add(item);
        _fixture.DbContext.Warehouses.Add(warehouse);
        _fixture.DbContext.Suppliers.Add(supplier);
        _fixture.DbContext.SaveChanges();

        _itemId = item.Id;
        _warehouseId = warehouse.Id;
        _supplierId = supplier.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    /// <summary>Midday, so a receipt date never straddles a boundary through time-zone conversion.</summary>
    private static readonly TimeOnly Midday = new(12, 0);

    private static GetSupplierScorecardsQuery WholePeriod() =>
        new(new DateOnly(2000, 1, 1), new DateOnly(2100, 1, 1));

    /// <summary>
    /// Places an order, schedules it for a due date, and optionally receives it on a given day with a
    /// stated inspection outcome — the whole chain a scorecard reads.
    /// </summary>
    private async Task<Guid> OrderAsync(
        decimal orderedQuantity,
        DateOnly dueDate,
        DateOnly? receivedOn = null,
        decimal? receivedQuantity = null,
        decimal? acceptedQuantity = null,
        decimal? rejectedQuantity = null,
        bool coldChainIntact = true,
        Guid? supplierId = null)
    {
        var po = PurchaseOrder.Create($"PO-{Guid.CreateVersion7().ToString()[^6..]}", supplierId ?? _supplierId, _warehouseId);
        po.AddLine(_itemId, orderedQuantity);
        po.Submit();
        po.Approve(Guid.NewGuid(), DateTimeOffset.UtcNow);

        var line = po.Lines.First();
        po.AddDeliverySchedule(line.Id, orderedQuantity, dueDate, null);

        _fixture.DbContext.PurchaseOrders.Add(po);
        await _fixture.DbContext.SaveChangesAsync();

        if (receivedOn is not { } receiptDay)
        {
            _fixture.DbContext.ChangeTracker.Clear();
            return po.Id;
        }

        var receipt = GoodsReceipt.Create(
            id => $"GRN-{id.ToString()[^6..]}", po.Id, _warehouseId,
            new DateTimeOffset(receiptDay.ToDateTime(Midday), TimeSpan.Zero),
            coldChainIntact: coldChainIntact);

        receipt.AddLine(line.Id, _itemId, receivedQuantity ?? orderedQuantity);
        _fixture.DbContext.GoodsReceipts.Add(receipt);
        await _fixture.DbContext.SaveChangesAsync();

        if (acceptedQuantity is { } accepted)
        {
            var inspection = QualityInspection.Create(
                id => $"QI-{id.ToString()[^6..]}", receipt.Id, Guid.NewGuid(),
                new DateTimeOffset(receiptDay.ToDateTime(Midday), TimeSpan.Zero), null);

            inspection.AddLine(
                receipt.Lines.First().Id, _itemId, receivedQuantity ?? orderedQuantity,
                acceptedQuantity: accepted,
                rejectedQuantity: rejectedQuantity ?? 0m);

            _fixture.DbContext.QualityInspections.Add(inspection);
            await _fixture.DbContext.SaveChangesAsync();
        }

        _fixture.DbContext.ChangeTracker.Clear();
        return po.Id;
    }

    private async Task<SupplierPeriodScorecardDto> ScoreAsync(GetSupplierScorecardsQuery? query = null)
    {
        var result = await new GetSupplierScorecardsQueryHandler(_fixture.DbContext)
            .Handle(query ?? WholePeriod(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        return Assert.Single(result.Value.Scorecards);
    }

    [RequiresPostgresFact]
    public async Task ASupplierWithNoActivity_IsUnratedRatherThanZeroRated()
    {
        // "No deliveries" and "no deliveries on time" look identical as a number and mean opposite
        // things. Scoring an untested supplier zero would rank them below a genuinely bad one.
        var card = await ScoreAsync();

        Assert.Null(card.OverallScore);
        Assert.Null(card.OnTimeDeliveryPercent);
        Assert.Null(card.QualityAcceptancePercent);
        Assert.Null(card.FillRatePercent);
    }

    [RequiresPostgresFact]
    public async Task ADeliveryOnTheDueDate_CountsAsOnTime()
    {
        await OrderAsync(100m, new DateOnly(2026, 6, 10), receivedOn: new DateOnly(2026, 6, 10));

        var card = await ScoreAsync();

        Assert.Equal(1, card.DeliveriesOnTime);
        Assert.Equal(0, card.DeliveriesLate);
        Assert.Equal(100m, card.OnTimeDeliveryPercent);
    }

    [RequiresPostgresFact]
    public async Task ALateDelivery_IsCountedWithItsDelay()
    {
        await OrderAsync(100m, new DateOnly(2026, 6, 10), receivedOn: new DateOnly(2026, 6, 15));

        var card = await ScoreAsync();

        Assert.Equal(0, card.DeliveriesOnTime);
        Assert.Equal(1, card.DeliveriesLate);
        Assert.Equal(0m, card.OnTimeDeliveryPercent);
        Assert.Equal(5m, card.AverageDelayDays);
    }

    [RequiresPostgresFact]
    public async Task OnTimePercent_IsTheShareOfDeliveriesJudged()
    {
        await OrderAsync(10m, new DateOnly(2026, 6, 10), receivedOn: new DateOnly(2026, 6, 10));
        await OrderAsync(10m, new DateOnly(2026, 6, 11), receivedOn: new DateOnly(2026, 6, 11));
        await OrderAsync(10m, new DateOnly(2026, 6, 12), receivedOn: new DateOnly(2026, 6, 12));
        await OrderAsync(10m, new DateOnly(2026, 6, 13), receivedOn: new DateOnly(2026, 6, 20));

        var card = await ScoreAsync();

        Assert.Equal(3, card.DeliveriesOnTime);
        Assert.Equal(1, card.DeliveriesLate);
        Assert.Equal(75m, card.OnTimeDeliveryPercent);
    }

    [RequiresPostgresFact]
    public async Task Lateness_IsMeasuredAgainstTheConfirmedDateWhereThereIsOne()
    {
        // Requested the 10th, the supplier confirmed the 20th, delivered on the 20th. Judging them
        // against a date they never agreed to would measure the buyer's optimism, not their record.
        var po = PurchaseOrder.Create("PO-CONF", _supplierId, _warehouseId);
        po.AddLine(_itemId, 10m);
        po.Submit();
        po.Approve(Guid.NewGuid(), DateTimeOffset.UtcNow);

        var line = po.Lines.First();
        po.AddDeliverySchedule(line.Id, 10m, new DateOnly(2026, 6, 10), null);
        _fixture.DbContext.PurchaseOrders.Add(po);
        await _fixture.DbContext.SaveChangesAsync();

        var schedule = await _fixture.DbContext.PurchaseOrderDeliverySchedules
            .SingleAsync(s => s.PurchaseOrderLineId == line.Id);
        _fixture.DbContext.Entry(schedule).Property("ConfirmedDate").CurrentValue = new DateOnly(2026, 6, 20);
        await _fixture.DbContext.SaveChangesAsync();

        var receipt = GoodsReceipt.Create(
            id => $"GRN-{id.ToString()[^6..]}", po.Id, _warehouseId,
            new DateTimeOffset(new DateOnly(2026, 6, 20).ToDateTime(Midday), TimeSpan.Zero));
        receipt.AddLine(line.Id, _itemId, 10m);
        _fixture.DbContext.GoodsReceipts.Add(receipt);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var card = await ScoreAsync();

        Assert.Equal(1, card.DeliveriesOnTime);
        Assert.Equal(0, card.DeliveriesLate);
    }

    [RequiresPostgresFact]
    public async Task FillRate_ReflectsAShortShipment()
    {
        await OrderAsync(100m, new DateOnly(2026, 6, 10),
            receivedOn: new DateOnly(2026, 6, 10), receivedQuantity: 80m);

        var card = await ScoreAsync();

        Assert.Equal(100m, card.QuantityOrdered);
        Assert.Equal(80m, card.QuantityReceived);
        Assert.Equal(80m, card.FillRatePercent);
    }

    [RequiresPostgresFact]
    public async Task FillRate_IsCappedAtOneHundredForOverDelivery()
    {
        // Over-delivery is a different problem from under-delivery. Letting it exceed 100 would let a
        // supplier offset short shipments elsewhere by over-shipping here.
        await OrderAsync(100m, new DateOnly(2026, 6, 10),
            receivedOn: new DateOnly(2026, 6, 10), receivedQuantity: 130m);

        var card = await ScoreAsync();

        Assert.Equal(100m, card.FillRatePercent);
    }

    [RequiresPostgresFact]
    public async Task Quality_IsTheShareOfInspectedQuantityAccepted()
    {
        await OrderAsync(100m, new DateOnly(2026, 6, 10),
            receivedOn: new DateOnly(2026, 6, 10),
            acceptedQuantity: 90m, rejectedQuantity: 10m);

        var card = await ScoreAsync();

        Assert.Equal(100m, card.QuantityInspected);
        Assert.Equal(10m, card.QuantityRejected);
        Assert.Equal(90m, card.QualityAcceptancePercent);
    }

    [RequiresPostgresFact]
    public async Task Quality_IsUnratedWhenNothingHasBeenInspected()
    {
        // Goods not yet inspected have not failed inspection. Scoring the absence as failure would
        // rank a supplier whose delivery is still on the dock below one that genuinely failed.
        await OrderAsync(100m, new DateOnly(2026, 6, 10), receivedOn: new DateOnly(2026, 6, 10));

        var card = await ScoreAsync();

        Assert.Null(card.QualityAcceptancePercent);
        Assert.NotNull(card.OverallScore);
    }

    [RequiresPostgresFact]
    public async Task TheCompositeRenormalisesOverTheMeasuresThatHaveData()
    {
        // On time and fully shipped, never inspected: the score reflects the two measures that exist
        // rather than being dragged down by a third that was never taken.
        await OrderAsync(100m, new DateOnly(2026, 6, 10), receivedOn: new DateOnly(2026, 6, 10));

        var card = await ScoreAsync();

        Assert.Equal(100m, card.OverallScore);
        Assert.Equal("A", card.Grade);
    }

    [RequiresPostgresFact]
    public async Task TheCompositeIsWeighted()
    {
        // Perfect on time and fill rate, half the goods rejected. With quality at 40% weight the
        // composite must land between the extremes rather than at either.
        await OrderAsync(100m, new DateOnly(2026, 6, 10),
            receivedOn: new DateOnly(2026, 6, 10),
            acceptedQuantity: 50m, rejectedQuantity: 50m);

        var card = await ScoreAsync();

        Assert.Equal(50m, card.QualityAcceptancePercent);
        Assert.Equal(80m, card.OverallScore);
        Assert.Equal("C", card.Grade);
    }

    [RequiresPostgresFact]
    public async Task CustomWeightsChangeTheComposite()
    {
        await OrderAsync(100m, new DateOnly(2026, 6, 10),
            receivedOn: new DateOnly(2026, 6, 10),
            acceptedQuantity: 50m, rejectedQuantity: 50m);

        // Quality alone.
        var result = await new GetSupplierScorecardsQueryHandler(_fixture.DbContext).Handle(
            new GetSupplierScorecardsQuery(
                new DateOnly(2000, 1, 1), new DateOnly(2100, 1, 1),
                OnTimeWeight: 0m, QualityWeight: 1m, FillRateWeight: 0m),
            CancellationToken.None);

        Assert.Equal(50m, Assert.Single(result.Value.Scorecards).OverallScore);
    }

    [RequiresPostgresFact]
    public async Task ColdChainFailuresAreCounted()
    {
        await OrderAsync(100m, new DateOnly(2026, 6, 10),
            receivedOn: new DateOnly(2026, 6, 10), coldChainIntact: false);

        var card = await ScoreAsync();

        Assert.Equal(1, card.ColdChainFailures);
    }

    [RequiresPostgresFact]
    public async Task OrdersOutsideThePeriodAreExcluded()
    {
        await OrderAsync(100m, new DateOnly(2026, 6, 10), receivedOn: new DateOnly(2026, 6, 10));

        var result = await new GetSupplierScorecardsQueryHandler(_fixture.DbContext).Handle(
            new GetSupplierScorecardsQuery(new DateOnly(1990, 1, 1), new DateOnly(1990, 12, 31)),
            CancellationToken.None);

        var card = Assert.Single(result.Value.Scorecards);
        Assert.Equal(0, card.OrdersPlaced);
        Assert.Null(card.OverallScore);
    }

    [RequiresPostgresFact]
    public async Task RefusesAPeriodThatEndsBeforeItStarts()
    {
        var result = await new GetSupplierScorecardsQueryHandler(_fixture.DbContext).Handle(
            new GetSupplierScorecardsQuery(new DateOnly(2026, 6, 30), new DateOnly(2026, 6, 1)),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Scorecard.InvalidPeriod", result.FirstError.Code);
    }

    [RequiresPostgresFact]
    public async Task RefusesWeightsThatAreAllZero()
    {
        var result = await new GetSupplierScorecardsQueryHandler(_fixture.DbContext).Handle(
            new GetSupplierScorecardsQuery(
                new DateOnly(2000, 1, 1), new DateOnly(2100, 1, 1),
                OnTimeWeight: 0m, QualityWeight: 0m, FillRateWeight: 0m),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Scorecard.InvalidWeights", result.FirstError.Code);
    }

    [RequiresPostgresFact]
    public async Task RatedSuppliersRankAboveUnratedOnes()
    {
        var quiet = Supplier.Create("SUP2", "Quiet Supplier");
        _fixture.DbContext.Suppliers.Add(quiet);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        await OrderAsync(100m, new DateOnly(2026, 6, 10), receivedOn: new DateOnly(2026, 6, 10));

        var result = await new GetSupplierScorecardsQueryHandler(_fixture.DbContext)
            .Handle(WholePeriod(), CancellationToken.None);

        Assert.Equal(1, result.Value.SuppliersRated);
        Assert.Equal(1, result.Value.SuppliersUnrated);
        Assert.Equal(_supplierId, result.Value.Scorecards[0].SupplierId);
        Assert.Null(result.Value.Scorecards[1].OverallScore);
    }

    [RequiresPostgresFact]
    public async Task AVoidedReceipt_ContributesNothing_EvenAfterItWasInspected()
    {
        // Received late, short, and with a rejection -- every count a scorecard keeps. Then voided,
        // which (HIS-006) is allowed after inspection: the stock goes back out, the order's received
        // quantity is restored, and the inspection is reversed. The scorecard must read as though
        // the delivery never happened rather than keep blaming the supplier for a disowned document.
        var poId = await OrderAsync(100m, new DateOnly(2026, 6, 10),
            receivedOn: new DateOnly(2026, 6, 15), receivedQuantity: 80m,
            acceptedQuantity: 70m, rejectedQuantity: 10m);

        var receipt = await _fixture.DbContext.GoodsReceipts.SingleAsync(r => r.PurchaseOrderId == poId);
        var inspection = await _fixture.DbContext.QualityInspections.Include(i => i.Lines)
            .SingleAsync(i => i.GoodsReceiptId == receipt.Id);
        inspection.Complete(allReceiptLinesInspected: true, poId);
        inspection.Reverse(receipt.Number);
        receipt.Void();
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var card = await ScoreAsync();

        Assert.Equal(0, card.DeliveriesLate);
        Assert.Null(card.OnTimeDeliveryPercent);
        Assert.Equal(0m, card.QuantityReceived);
        Assert.Equal(0m, card.QuantityInspected);
        Assert.Equal(0m, card.QuantityRejected);
        Assert.Null(card.QualityAcceptancePercent);
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync() => _fixture.DisposeAsync().AsTask();
}
