using GreenLand.Application.Features.Inventory.SupplierPerformance;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Inventory.SupplierPerformance;

/// <summary>
/// HIS-043 moved the scorecard's per-supplier fold into grouped SQL. The figures must not move with
/// it: this seeds two suppliers with every kind of row the fold reads -- on-time and late receipts,
/// an order with no schedule (not judged), a voided receipt that was inspected (nothing -- the receipt
/// filter drops its reversed inspection with it), discrepancies, a cold-chain failure, open and
/// completed returns, an order outside the period -- and compares the handler with the previous
/// in-memory fold, ported here verbatim.
/// </summary>
public class ScorecardFoldParityTests : IAsyncLifetime
{
    private readonly PostgresFixture _fixture = new();
    private readonly Guid _warehouseId;
    private readonly Guid _itemId;
    private readonly Guid _alphaId;
    private readonly Guid _betaId;

    private static readonly TimeOnly Midday = new(12, 0);
    private static readonly DateOnly PeriodStart = new(2026, 1, 1);
    private static readonly DateOnly PeriodEnd = new(2026, 12, 31);

    public ScorecardFoldParityTests()
    {
        var category = ItemCategory.Create("CAT1", "Category 1");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var item = Item.Create("ITEM1", "Item One", category.Id, uom.Id);
        var warehouse = Warehouse.Create("WH1", "Warehouse One");
        var alpha = Supplier.Create("ALPHA", "Alpha Supplies");
        var beta = Supplier.Create("BETA", "Beta Medical");

        _fixture.DbContext.AddRange(category, uom, item, warehouse, alpha, beta);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _itemId = item.Id;
        _warehouseId = warehouse.Id;
        _alphaId = alpha.Id;
        _betaId = beta.Id;
    }

    public async Task InitializeAsync()
    {
        // Alpha: on time, late by 3 days (with a discrepancy and a failed cold chain), unscheduled, voided.
        await OrderAsync(_alphaId, 10m, new DateOnly(2026, 3, 1), receivedOn: new DateOnly(2026, 2, 27), accepted: 9m, rejected: 1m);
        await OrderAsync(_alphaId, 20m, new DateOnly(2026, 4, 1), receivedOn: new DateOnly(2026, 4, 4), receivedQuantity: 18m, accepted: 18m, rejected: 0m,
            coldChainIntact: false, discrepancies: 2);
        await OrderAsync(_alphaId, 5m, due: null, receivedOn: new DateOnly(2026, 5, 5));
        await OrderAsync(_alphaId, 7m, new DateOnly(2026, 6, 1), receivedOn: new DateOnly(2026, 6, 1), accepted: 7m, rejected: 0m, voided: true);
        await OrderAsync(_alphaId, 99m, new DateOnly(2025, 6, 1), receivedOn: new DateOnly(2025, 6, 1), createdAt: new DateOnly(2025, 5, 1));

        // Beta: two late receipts (1 and 6 days), one inspected, an open and a completed return.
        await OrderAsync(_betaId, 30m, new DateOnly(2026, 2, 1), receivedOn: new DateOnly(2026, 2, 2), accepted: 25m, rejected: 5m);
        await OrderAsync(_betaId, 40m, new DateOnly(2026, 8, 10), receivedOn: new DateOnly(2026, 8, 16), receivedQuantity: 45m);
        await ReturnAsync(_betaId, complete: false);
        await ReturnAsync(_betaId, complete: true);
    }

    public Task DisposeAsync()
    {
        _fixture.Dispose();
        return Task.CompletedTask;
    }

    [RequiresPostgresFact]
    public async Task TheGroupedFold_ReportsExactlyWhatTheInMemoryFoldDid()
    {
        var query = new GetSupplierScorecardsQuery(PeriodStart, PeriodEnd);

        var result = await new GetSupplierScorecardsQueryHandler(_fixture.DbContext).Handle(query, CancellationToken.None);
        var reference = await ReferenceFoldAsync(query);

        Assert.True(result.IsSuccess);
        Assert.Equal(reference.SuppliersRated, result.Value.SuppliersRated);
        Assert.Equal(reference.SuppliersUnrated, result.Value.SuppliersUnrated);
        Assert.Equal(reference.Scorecards, result.Value.Scorecards);

        // And the seed produced the shapes it meant to, so the parity is not two zeros agreeing.
        var alpha = result.Value.Scorecards.Single(s => s.SupplierId == _alphaId);
        Assert.Equal(4, alpha.OrdersPlaced);
        Assert.Equal(3, alpha.OrdersReceived);
        Assert.Equal(1, alpha.DeliveriesOnTime);
        Assert.Equal(1, alpha.DeliveriesLate);
        Assert.Equal(3m, alpha.AverageDelayDays);
        Assert.Equal(2, alpha.ReceiptsWithDiscrepancies);
        Assert.Equal(1, alpha.ColdChainFailures);

        var beta = result.Value.Scorecards.Single(s => s.SupplierId == _betaId);
        Assert.Equal(2, beta.DeliveriesLate);
        Assert.Equal(3.5m, beta.AverageDelayDays);
        Assert.Equal(30m, beta.QuantityInspected);
        Assert.Equal(1, beta.OpenSupplierReturns);
    }

    // ---- seed helpers ----

    private async Task OrderAsync(
        Guid supplierId, decimal ordered, DateOnly? due, DateOnly? receivedOn = null, decimal? receivedQuantity = null,
        decimal? accepted = null, decimal? rejected = null, bool coldChainIntact = true, int discrepancies = 0,
        bool voided = false, DateOnly? createdAt = null)
    {
        var po = PurchaseOrder.Create($"PO-{Guid.CreateVersion7().ToString()[^6..]}", supplierId, _warehouseId);
        po.AddLine(_itemId, ordered);
        po.Submit();
        po.Approve(Guid.NewGuid(), DateTimeOffset.UtcNow);
        var line = po.Lines.First();

        if (due is { } dueDate)
            po.AddDeliverySchedule(line.Id, ordered, dueDate, null);

        _fixture.DbContext.PurchaseOrders.Add(po);
        await _fixture.DbContext.SaveChangesAsync();

        if (createdAt is { } created)
        {
            await _fixture.DbContext.PurchaseOrders
                .Where(p => p.Id == po.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.CreatedAt, new DateTimeOffset(created.ToDateTime(Midday), TimeSpan.Zero)));
        }

        if (receivedOn is not { } receiptDay)
        {
            _fixture.DbContext.ChangeTracker.Clear();
            return;
        }

        var receipt = GoodsReceipt.Create(
            id => $"GRN-{id.ToString()[^6..]}", po.Id, _warehouseId,
            new DateTimeOffset(receiptDay.ToDateTime(Midday), TimeSpan.Zero),
            coldChainIntact: coldChainIntact);
        receipt.AddLine(line.Id, _itemId, receivedQuantity ?? ordered);

        for (var i = 0; i < discrepancies; i++)
            receipt.AddDiscrepancy(receipt.Lines.First().Id, ReceiptDiscrepancyType.ShortQuantity, $"Short {i + 1}", ordered, receivedQuantity ?? ordered);

        _fixture.DbContext.GoodsReceipts.Add(receipt);
        await _fixture.DbContext.SaveChangesAsync();

        if (accepted is { } acceptedQuantity)
        {
            var inspection = QualityInspection.Create(
                id => $"QI-{id.ToString()[^6..]}", receipt.Id, Guid.NewGuid(),
                new DateTimeOffset(receiptDay.ToDateTime(Midday), TimeSpan.Zero), null);
            inspection.AddLine(receipt.Lines.First().Id, _itemId, receivedQuantity ?? ordered, acceptedQuantity: acceptedQuantity, rejectedQuantity: rejected ?? 0m);
            _fixture.DbContext.QualityInspections.Add(inspection);

            await _fixture.DbContext.SaveChangesAsync();
        }

        if (voided)
        {
            receipt.Void();
            await _fixture.DbContext.SaveChangesAsync();
        }

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private async Task ReturnAsync(Guid supplierId, bool complete)
    {
        var supplierReturn = SupplierReturn.Create(id => $"SR-{id.ToString()[^6..]}", supplierId, _warehouseId, SupplierReturnReason.Damage);
        supplierReturn.AddLine(_itemId, 1m, StockStatus.Available);

        if (complete)
            supplierReturn.Complete(Guid.NewGuid(), DateTimeOffset.UtcNow);

        _fixture.DbContext.SupplierReturns.Add(supplierReturn);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    // ---- the fold as it was before HIS-043, kept only to prove the SQL says the same ----

    private async Task<SupplierScorecardReportDto> ReferenceFoldAsync(GetSupplierScorecardsQuery request)
    {
        var dbContext = _fixture.DbContext;
        var from = new DateTimeOffset(request.PeriodStart.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        var to = new DateTimeOffset(request.PeriodEnd.ToDateTime(TimeOnly.MaxValue), TimeSpan.Zero);

        var suppliers = await dbContext.Suppliers.AsNoTracking().Where(s => s.IsActive)
            .Select(s => new { s.Id, s.Code, s.Name, s.ArabicName }).ToListAsync();
        var supplierIds = suppliers.Select(s => s.Id).ToList();

        var ordersInPeriod = await dbContext.PurchaseOrders.AsNoTracking()
            .Where(p => supplierIds.Contains(p.SupplierId) && p.CreatedAt >= from && p.CreatedAt <= to)
            .Select(p => new { p.Id, p.SupplierId }).ToListAsync();
        var orderIds = ordersInPeriod.Select(p => p.Id).ToList();

        var orderLines = await dbContext.PurchaseOrderLines.AsNoTracking()
            .Where(l => orderIds.Contains(l.PurchaseOrderId))
            .Select(l => new { l.Id, l.PurchaseOrderId, l.OrderedQuantity }).ToListAsync();
        var lineIds = orderLines.Select(l => l.Id).ToList();

        var schedules = await dbContext.PurchaseOrderDeliverySchedules.AsNoTracking()
            .Where(s => lineIds.Contains(s.PurchaseOrderLineId))
            .Select(s => new { s.PurchaseOrderLineId, s.RequestedDate, s.ConfirmedDate }).ToListAsync();

        var receipts = await dbContext.GoodsReceipts.AsNoTracking()
            .Where(r => orderIds.Contains(r.PurchaseOrderId) && r.Status != GoodsReceiptStatus.Voided)
            .Select(r => new { r.Id, r.PurchaseOrderId, r.ReceivedAt, r.ColdChainIntact }).ToListAsync();
        var receiptIds = receipts.Select(r => r.Id).ToList();

        var receiptLines = await dbContext.GoodsReceiptLines.AsNoTracking()
            .Where(l => receiptIds.Contains(l.GoodsReceiptId)).Select(l => new { l.GoodsReceiptId, l.Quantity }).ToListAsync();
        var discrepancies = await dbContext.ReceiptDiscrepancies.AsNoTracking()
            .Where(d => receiptIds.Contains(d.GoodsReceiptId)).Select(d => new { d.GoodsReceiptId }).ToListAsync();
        var inspections = await dbContext.QualityInspections.AsNoTracking()
            .Where(i => receiptIds.Contains(i.GoodsReceiptId) && i.Status != QualityInspectionStatus.Reversed)
            .Select(i => new { i.Id, i.GoodsReceiptId }).ToListAsync();
        var inspectionIds = inspections.Select(i => i.Id).ToList();
        var inspectionLines = await dbContext.QualityInspectionLines.AsNoTracking()
            .Where(l => inspectionIds.Contains(l.QualityInspectionId))
            .Select(l => new { l.QualityInspectionId, l.AcceptedQuantity, l.RejectedQuantity }).ToListAsync();
        var supplierReturns = await dbContext.SupplierReturns.AsNoTracking()
            .Where(r => supplierIds.Contains(r.SupplierId)).Select(r => new { r.SupplierId, r.Status }).ToListAsync();

        var receiptQuantityById = receiptLines.GroupBy(l => l.GoodsReceiptId).ToDictionary(g => g.Key, g => g.Sum(l => l.Quantity));
        var inspectionByReceipt = inspections.ToDictionary(i => i.Id, i => i.GoodsReceiptId);

        var scorecards = new List<SupplierPeriodScorecardDto>();
        var unrated = 0;

        foreach (var supplier in suppliers)
        {
            var theirOrders = ordersInPeriod.Where(o => o.SupplierId == supplier.Id).Select(o => o.Id).ToHashSet();
            var theirLines = orderLines.Where(l => theirOrders.Contains(l.PurchaseOrderId)).ToList();
            var theirLineIds = theirLines.Select(l => l.Id).ToHashSet();
            var theirReceipts = receipts.Where(r => theirOrders.Contains(r.PurchaseOrderId)).ToList();

            var dueByOrder = theirLines
                .Join(schedules.Where(s => theirLineIds.Contains(s.PurchaseOrderLineId)),
                    l => l.Id, s => s.PurchaseOrderLineId, (l, s) => new { l.PurchaseOrderId, Due = s.ConfirmedDate ?? s.RequestedDate })
                .GroupBy(x => x.PurchaseOrderId)
                .ToDictionary(g => g.Key, g => g.Max(x => x.Due));

            var onTime = 0;
            var late = 0;
            var delayDays = new List<int>();

            foreach (var receipt in theirReceipts)
            {
                if (!dueByOrder.TryGetValue(receipt.PurchaseOrderId, out var due))
                    continue;

                var receivedOn = DateOnly.FromDateTime(receipt.ReceivedAt.UtcDateTime);

                if (receivedOn <= due)
                    onTime++;
                else
                {
                    late++;
                    delayDays.Add(receivedOn.DayNumber - due.DayNumber);
                }
            }

            var deliveriesJudged = onTime + late;
            var quantityOrdered = theirLines.Sum(l => l.OrderedQuantity);
            var quantityReceived = theirReceipts.Sum(r => receiptQuantityById.GetValueOrDefault(r.Id));
            var theirReceiptIds = theirReceipts.Select(r => r.Id).ToHashSet();
            var theirInspectionLines = inspectionLines
                .Where(l => inspectionByReceipt.TryGetValue(l.QualityInspectionId, out var receiptId) && theirReceiptIds.Contains(receiptId))
                .ToList();
            var accepted = theirInspectionLines.Sum(l => l.AcceptedQuantity);
            var rejected = theirInspectionLines.Sum(l => l.RejectedQuantity);
            var inspected = accepted + rejected;

            var onTimePercent = deliveriesJudged > 0 ? onTime * 100m / deliveriesJudged : (decimal?)null;
            var qualityPercent = inspected > 0 ? accepted * 100m / inspected : (decimal?)null;
            var fillRatePercent = quantityOrdered > 0 ? Math.Min(100m, quantityReceived * 100m / quantityOrdered) : (decimal?)null;

            var (score, grade) = ReferenceScore(onTimePercent, qualityPercent, fillRatePercent, request.OnTimeWeight, request.QualityWeight, request.FillRateWeight);

            if (score is null)
                unrated++;

            scorecards.Add(new SupplierPeriodScorecardDto(
                supplier.Id, supplier.Code, supplier.Name, supplier.ArabicName,
                theirOrders.Count, theirReceipts.Count, onTime, late, onTimePercent,
                delayDays.Count > 0 ? (decimal)delayDays.Average() : null,
                quantityOrdered, quantityReceived, fillRatePercent, inspected, rejected, qualityPercent,
                discrepancies.Count(d => theirReceiptIds.Contains(d.GoodsReceiptId)),
                theirReceipts.Count(r => r.ColdChainIntact == false),
                supplierReturns.Count(r => r.SupplierId == supplier.Id && r.Status != SupplierReturnStatus.Completed),
                score, grade));
        }

        var ordered = scorecards.OrderByDescending(s => s.OverallScore ?? -1m).ThenBy(s => s.SupplierName).ToList();
        return new SupplierScorecardReportDto(request.PeriodStart, request.PeriodEnd, ordered.Count - unrated, unrated, ordered);
    }

    private static (decimal? Score, string? Grade) ReferenceScore(
        decimal? onTimePercent, decimal? qualityPercent, decimal? fillRatePercent, decimal onTimeWeight, decimal qualityWeight, decimal fillRateWeight)
    {
        var weighted = 0m;
        var appliedWeight = 0m;

        foreach (var (value, weight) in new[] { (onTimePercent, onTimeWeight), (qualityPercent, qualityWeight), (fillRatePercent, fillRateWeight) })
        {
            if (value is not { } measure || weight <= 0)
                continue;

            weighted += measure * weight;
            appliedWeight += weight;
        }

        if (appliedWeight <= 0)
            return (null, null);

        var score = Math.Round(weighted / appliedWeight, 2);
        var grade = score switch { >= 95m => "A", >= 85m => "B", >= 70m => "C", >= 50m => "D", _ => "E" };
        return (score, grade);
    }
}
