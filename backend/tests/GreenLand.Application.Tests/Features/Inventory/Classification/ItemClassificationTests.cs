using GreenLand.Application.Features.Inventory.Classification;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Inventory.Classification;

/// <summary>
/// Covers the distinction the feature exists for (spec §25): ABC is arithmetic over consumption value
/// and gets recomputed; VED is a clinical judgement and must survive every recomputation untouched.
/// </summary>
public class ItemClassificationTests : IAsyncLifetime
{
    private readonly PostgresFixture _fixture = new();
    private readonly FakeDateTimeProvider _clock = new();

    private readonly Guid _warehouseId;
    private readonly Guid _categoryId;
    private readonly Guid _uomId;

    public ItemClassificationTests()
    {
        var category = ItemCategory.Create("CAT1", "Category 1");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var warehouse = Warehouse.Create("WH1", "Warehouse One");

        _fixture.DbContext.ItemCategories.Add(category);
        _fixture.DbContext.UnitsOfMeasure.Add(uom);
        _fixture.DbContext.Warehouses.Add(warehouse);
        _fixture.DbContext.SaveChanges();

        _categoryId = category.Id;
        _uomId = uom.Id;
        _warehouseId = warehouse.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private RunAbcAnalysisCommandHandler AbcHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _clock);

    private SetItemVedCommandHandler VedHandler(Guid? userId = null) =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _clock,
            new FakeCurrentUserService { UserId = userId ?? Guid.NewGuid() });

    private async Task<Guid> ItemAsync(string code)
    {
        var item = Item.Create(code, $"Item {code}", _categoryId, _uomId);
        _fixture.DbContext.Items.Add(item);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();
        return item.Id;
    }

    /// <summary>Records a receipt at a known unit cost and then issues stock, so the item has value.</summary>
    private async Task ConsumeAsync(Guid itemId, decimal quantity, decimal unitCost)
    {
        var supplier = await _fixture.DbContext.Suppliers.FirstOrDefaultAsync();
        if (supplier is null)
        {
            supplier = Supplier.Create("SUP1", "Supplier One");
            _fixture.DbContext.Suppliers.Add(supplier);
            await _fixture.DbContext.SaveChangesAsync();
        }

        // A receipt line is where a recorded unit cost lives, and it hangs off a purchase order line.
        var po = PurchaseOrder.Create($"PO-{itemId.ToString()[^6..]}", supplier.Id, _warehouseId);
        po.AddLine(itemId, quantity + 100m);
        po.Submit();
        po.Approve(Guid.NewGuid(), DateTimeOffset.UtcNow);
        _fixture.DbContext.PurchaseOrders.Add(po);
        await _fixture.DbContext.SaveChangesAsync();

        var receipt = GoodsReceipt.Create(
            id => $"GRN-{id.ToString()[^6..]}", po.Id, _warehouseId, _clock.UtcNow);
        receipt.AddLine(po.Lines.First().Id, itemId, quantity + 100m, unitCost: unitCost);
        _fixture.DbContext.GoodsReceipts.Add(receipt);
        await _fixture.DbContext.SaveChangesAsync();

        var receiptIn = InventoryTransaction.Create(
            InventoryTransactionType.Receipt, itemId, _warehouseId, quantity + 100m, stockStatus: StockStatus.Available);
        var issue = InventoryTransaction.Create(
            InventoryTransactionType.Issue, itemId, _warehouseId, quantity, stockStatus: StockStatus.Available);

        foreach (var tx in new[] { receiptIn, issue })
        {
            await _fixture.UnitOfWork.Repository<InventoryTransaction>().AddAsync(tx, CancellationToken.None);
            await StockBalanceProjector.ApplyAsync(_fixture.DbContext, tx, CancellationToken.None);
        }

        await _fixture.UnitOfWork.SaveChangesAsync(CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private static RunAbcAnalysisCommand WholePeriod() =>
        new(new DateOnly(2000, 1, 1), new DateOnly(2100, 1, 1));

    [RequiresPostgresFact]
    public async Task Abc_PutsTheHighValueItemInClassA()
    {
        var expensive = await ItemAsync("ITEM-A");
        var cheap = await ItemAsync("ITEM-C");

        await ConsumeAsync(expensive, 100m, 50m);  // 5,000
        await ConsumeAsync(cheap, 10m, 1m);        //    10

        var result = await AbcHandler().Handle(WholePeriod(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.ItemsAnalysed);
        _fixture.DbContext.ChangeTracker.Clear();

        var classifications = await _fixture.DbContext.ItemClassifications.AsNoTracking().ToListAsync();
        Assert.Equal(AbcClass.A, classifications.Single(c => c.ItemId == expensive).Abc);
        Assert.Equal(5000m, classifications.Single(c => c.ItemId == expensive).AnnualConsumptionValue);
    }

    [RequiresPostgresFact]
    public async Task Abc_MeasuresConsumptionFromIssuesNotReceipts()
    {
        var item = await ItemAsync("ITEM-A");

        // 110 received, only 4 issued: the value should reflect the 4 that left the shelf.
        await ConsumeAsync(item, 4m, 25m);

        await AbcHandler().Handle(WholePeriod(), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var classification = await _fixture.DbContext.ItemClassifications.AsNoTracking().SingleAsync();
        Assert.Equal(100m, classification.AnnualConsumptionValue);
    }

    [RequiresPostgresFact]
    public async Task Abc_TreatsItemsWithNoRecordedCostAsClassC()
    {
        var priced = await ItemAsync("ITEM-A");
        var unpriced = await ItemAsync("ITEM-X");

        await ConsumeAsync(priced, 100m, 50m);

        // Issued but never received at a recorded cost -- contributes nothing rather than a guess.
        var receipt = InventoryTransaction.Create(
            InventoryTransactionType.Receipt, unpriced, _warehouseId, 100m, stockStatus: StockStatus.Available);
        var issue = InventoryTransaction.Create(
            InventoryTransactionType.Issue, unpriced, _warehouseId, 90m, stockStatus: StockStatus.Available);
        foreach (var tx in new[] { receipt, issue })
        {
            await _fixture.UnitOfWork.Repository<InventoryTransaction>().AddAsync(tx, CancellationToken.None);
            await StockBalanceProjector.ApplyAsync(_fixture.DbContext, tx, CancellationToken.None);
        }
        await _fixture.UnitOfWork.SaveChangesAsync(CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        await AbcHandler().Handle(WholePeriod(), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var classifications = await _fixture.DbContext.ItemClassifications.AsNoTracking().ToListAsync();
        Assert.Equal(AbcClass.C, classifications.Single(c => c.ItemId == unpriced).Abc);
        Assert.Equal(0m, classifications.Single(c => c.ItemId == unpriced).AnnualConsumptionValue);
    }

    [RequiresPostgresFact]
    public async Task Abc_IgnoresConsumptionOutsideThePeriod()
    {
        var item = await ItemAsync("ITEM-A");
        await ConsumeAsync(item, 100m, 50m);

        // A window that closed before anything was issued.
        var result = await AbcHandler().Handle(
            new RunAbcAnalysisCommand(new DateOnly(2000, 1, 1), new DateOnly(2000, 12, 31)),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(0, result.Value.ItemsAnalysed);
    }

    [RequiresPostgresFact]
    public async Task Abc_RefusesAPeriodThatEndsBeforeItStarts()
    {
        var result = await AbcHandler().Handle(
            new RunAbcAnalysisCommand(new DateOnly(2026, 6, 1), new DateOnly(2026, 1, 1)), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Abc.InvalidPeriod", result.FirstError.Code);
    }

    [RequiresPostgresFact]
    public async Task Abc_RefusesThresholdsThatDoNotRise()
    {
        var result = await AbcHandler().Handle(
            new RunAbcAnalysisCommand(new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31),
                ClassAThresholdPercent: 90m, ClassBThresholdPercent: 80m),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Abc.InvalidThresholds", result.FirstError.Code);
    }

    [RequiresPostgresFact]
    public async Task Ved_SurvivesARecalculationOfAbc()
    {
        // The case the whole design turns on: a cheap item that is nonetheless life-critical.
        var cheapButVital = await ItemAsync("ITEM-ADRENALINE");
        await ConsumeAsync(cheapButVital, 10m, 1m);

        var expensive = await ItemAsync("ITEM-IMPLANT");
        await ConsumeAsync(expensive, 100m, 500m);

        Assert.True((await VedHandler().Handle(
            new SetItemVedCommand(cheapButVital, VedClass.Vital, "Cardiac arrest protocol; no substitute on the crash trolley."),
            CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        await AbcHandler().Handle(WholePeriod(), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var classification = await _fixture.DbContext.ItemClassifications.AsNoTracking()
            .SingleAsync(c => c.ItemId == cheapButVital);

        // C by spend, Vital by consequence -- and the analysis left the judgement alone.
        Assert.Equal(AbcClass.C, classification.Abc);
        Assert.Equal(VedClass.Vital, classification.Ved);
        Assert.Equal("CV", classification.CombinedClass);
        Assert.NotNull(classification.VedRationale);
    }

    [RequiresPostgresFact]
    public async Task Ved_CanBeSetBeforeAnyAbcAnalysisHasRun()
    {
        var item = await ItemAsync("ITEM-A");

        Assert.True((await VedHandler().Handle(
            new SetItemVedCommand(item, VedClass.Essential, null), CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var classification = await _fixture.DbContext.ItemClassifications.AsNoTracking().SingleAsync();
        Assert.Equal(VedClass.Essential, classification.Ved);
        Assert.Null(classification.Abc);
        Assert.Null(classification.CombinedClass);
    }

    [RequiresPostgresFact]
    public async Task Ved_RecordsWhoMadeTheCall()
    {
        var item = await ItemAsync("ITEM-A");
        var pharmacistId = Guid.NewGuid();

        await VedHandler(pharmacistId).Handle(
            new SetItemVedCommand(item, VedClass.Vital, "Sole agent for anaphylaxis."), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var classification = await _fixture.DbContext.ItemClassifications.AsNoTracking().SingleAsync();
        Assert.Equal(pharmacistId, classification.VedSetByUserId);
        Assert.NotNull(classification.VedSetAt);
    }

    [RequiresPostgresFact]
    public async Task Ved_RefusesAnItemThatDoesNotExist()
    {
        var result = await VedHandler().Handle(
            new SetItemVedCommand(Guid.NewGuid(), VedClass.Vital, null), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Classification.InvalidItem", result.FirstError.Code);
    }

    [RequiresPostgresFact]
    public async Task CountInterval_IsMonthlyForAnythingVitalRegardlessOfCost()
    {
        var item = await ItemAsync("ITEM-CHEAP-VITAL");
        await ConsumeAsync(item, 1m, 1m);

        await VedHandler().Handle(new SetItemVedCommand(item, VedClass.Vital, null), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await new ListItemClassificationsQueryHandler(_fixture.DbContext)
            .Handle(new ListItemClassificationsQuery(), CancellationToken.None);

        var row = Assert.Single(result.Value);
        Assert.Equal(30, row.SuggestedCountIntervalDays);
    }

    [RequiresPostgresFact]
    public async Task CountInterval_IsAnnualForTheLongTail()
    {
        // A dominant item alongside it, so the cheap one genuinely lands in the tail rather than
        // being the only item and therefore 100% of value.
        var dominant = await ItemAsync("ITEM-BIG");
        await ConsumeAsync(dominant, 1000m, 100m);

        var tail = await ItemAsync("ITEM-CD");
        await ConsumeAsync(tail, 1m, 1m);

        await AbcHandler().Handle(WholePeriod(), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();
        await VedHandler().Handle(new SetItemVedCommand(tail, VedClass.Desirable, null), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await new ListItemClassificationsQueryHandler(_fixture.DbContext)
            .Handle(new ListItemClassificationsQuery(ItemId: tail), CancellationToken.None);

        var row = Assert.Single(result.Value);
        Assert.Equal(AbcClass.C, row.Abc);
        Assert.Equal(180, row.SuggestedCountIntervalDays);
    }

    [RequiresPostgresFact]
    public async Task List_FiltersByClass()
    {
        var vital = await ItemAsync("ITEM-V");
        var desirable = await ItemAsync("ITEM-D");
        await ConsumeAsync(vital, 5m, 10m);
        await ConsumeAsync(desirable, 5m, 10m);

        await VedHandler().Handle(new SetItemVedCommand(vital, VedClass.Vital, null), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();
        await VedHandler().Handle(new SetItemVedCommand(desirable, VedClass.Desirable, null), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await new ListItemClassificationsQueryHandler(_fixture.DbContext)
            .Handle(new ListItemClassificationsQuery(Ved: VedClass.Vital), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(vital, Assert.Single(result.Value).ItemId);
    }

    [RequiresPostgresFact]
    public async Task Unclassified_ListsItemsNobodyHasJudged()
    {
        var judged = await ItemAsync("ITEM-JUDGED");
        var unjudged = await ItemAsync("ITEM-UNJUDGED");

        await VedHandler().Handle(new SetItemVedCommand(judged, VedClass.Essential, null), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await new GetUnclassifiedItemsQueryHandler(_fixture.DbContext)
            .Handle(new GetUnclassifiedItemsQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(unjudged, Assert.Single(result.Value).ItemId);
    }

    [RequiresPostgresFact]
    public async Task Abc_RerunUpdatesTheExistingRowRatherThanAddingASecond()
    {
        var item = await ItemAsync("ITEM-A");
        await ConsumeAsync(item, 10m, 5m);

        await AbcHandler().Handle(WholePeriod(), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();
        await AbcHandler().Handle(WholePeriod(), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var count = await _fixture.DbContext.ItemClassifications.AsNoTracking().CountAsync(c => c.ItemId == item);
        Assert.Equal(1, count);
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync() => _fixture.DisposeAsync().AsTask();
}
