using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Inventory.Recalls;
using GreenLand.Application.Features.Inventory.Recalls.Queries.GetRecallSummary;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Inventory.Recalls;

/// <summary>
/// Covers both halves of a recall (spec §21.3, §29): the stock still on the shelf gets blocked, and
/// the patients who already received the batch get identified. The second half is the one that cannot
/// be fixed by moving stock around.
/// </summary>
public class ProductRecallTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeDateTimeProvider _clock = new();

    private readonly Guid _itemId;
    private readonly Guid _warehouseId;
    private readonly Guid _uomId;

    public ProductRecallTests()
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
        _uomId = uom.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private CreateProductRecallCommandHandler CreateHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _clock, _fixture.DocumentNumberGenerator);

    private ActivateProductRecallCommandHandler ActivateHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _clock, _fixture.ConcurrencyLock,
            new FakeCurrentUserService { UserId = Guid.NewGuid() });

    private CloseProductRecallCommandHandler CloseHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _clock, new FakeCurrentUserService { UserId = Guid.NewGuid() },
            new GreenLand.Application.Features.Pharmacy.Recalls.RecallReconciliationReader(_fixture.DbContext));

    private CancelProductRecallCommandHandler CancelHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _fixture.ConcurrencyLock);

    private async Task<decimal> BalanceAsync(StockStatus status) =>
        await _fixture.DbContext.StockBalances.AsNoTracking()
            .Where(b => b.ItemId == _itemId && b.WarehouseId == _warehouseId && b.StockStatus == status)
            .SumAsync(b => b.QuantityOnHand);

    /// <summary>Receives a lot into available stock so a recall has something to pull off the shelf.</summary>
    private async Task<Guid> ReceiveLotAsync(string lotNumber, decimal quantity)
    {
        var lot = StockLot.Create(_itemId, lotNumber, expiryDate: new DateOnly(2030, 1, 1));
        _fixture.DbContext.StockLots.Add(lot);
        await _fixture.DbContext.SaveChangesAsync();

        var receipt = InventoryTransaction.Create(
            InventoryTransactionType.Receipt, _itemId, _warehouseId, quantity,
            lotNumber: lotNumber, stockLotId: lot.Id, stockStatus: StockStatus.Available);

        await _fixture.UnitOfWork.Repository<InventoryTransaction>().AddAsync(receipt, CancellationToken.None);
        await StockBalanceProjector.ApplyAsync(_fixture.DbContext, receipt, CancellationToken.None);
        await _fixture.UnitOfWork.SaveChangesAsync(CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        return lot.Id;
    }

    private async Task<Guid> RaiseRecallAsync()
    {
        var result = await CreateHandler().Handle(
            new CreateProductRecallCommand(
                _itemId, RecallSource.Manufacturer, RecallClassification.ClassI,
                "Sterility breach reported by the manufacturer.", ExternalReference: "MFR-2026-118"),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();
        return result.Value;
    }

    [Fact]
    public async Task Create_BlocksNothing()
    {
        await ReceiveLotAsync("LOT-A", 10m);
        await RaiseRecallAsync();

        Assert.Equal(10m, await BalanceAsync(StockStatus.Available));
        Assert.Equal(0m, await BalanceAsync(StockStatus.RecallHold));
    }

    [Fact]
    public async Task Activate_MovesShelfStockIntoRecallHold()
    {
        await ReceiveLotAsync("LOT-A", 10m);
        var id = await RaiseRecallAsync();

        Assert.True((await ActivateHandler().Handle(new ActivateProductRecallCommand(id), CancellationToken.None)).IsSuccess);

        Assert.Equal(0m, await BalanceAsync(StockStatus.Available));
        Assert.Equal(10m, await BalanceAsync(StockStatus.RecallHold));
    }

    [Fact]
    public async Task Activate_FlagsTheLotSoPickingRefusesIt()
    {
        var lotId = await ReceiveLotAsync("LOT-A", 10m);
        var id = await RaiseRecallAsync();

        await ActivateHandler().Handle(new ActivateProductRecallCommand(id), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var lot = await _fixture.DbContext.StockLots.AsNoTracking().SingleAsync(l => l.Id == lotId);
        Assert.True(lot.IsRecallBlocked);
    }

    [Fact]
    public async Task Activate_CatchesEveryLotWhenTheNoticeNamesNone()
    {
        await ReceiveLotAsync("LOT-A", 4m);
        await ReceiveLotAsync("LOT-B", 6m);
        var id = await RaiseRecallAsync();

        await ActivateHandler().Handle(new ActivateProductRecallCommand(id), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.Equal(10m, await BalanceAsync(StockStatus.RecallHold));

        var recall = await _fixture.DbContext.ProductRecalls.AsNoTracking()
            .Include(r => r.Lots).SingleAsync(r => r.Id == id);
        Assert.Equal(2, recall.Lots.Count);
    }

    [Fact]
    public async Task Activate_LeavesUnnamedLotsAloneWhenTheNoticeNamesBatches()
    {
        var recalledLotId = await ReceiveLotAsync("LOT-A", 4m);
        await ReceiveLotAsync("LOT-B", 6m);
        var id = await RaiseRecallAsync();

        await ActivateHandler().Handle(
            new ActivateProductRecallCommand(id, [recalledLotId]), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.Equal(4m, await BalanceAsync(StockStatus.RecallHold));
        Assert.Equal(6m, await BalanceAsync(StockStatus.Available));
    }

    [Fact]
    public async Task Activate_RecordsALotThatIsEntirelyIssuedWithZeroBlocked()
    {
        // Received then fully issued: nothing to pull back, but the batch still reached someone.
        var lotId = await ReceiveLotAsync("LOT-A", 5m);
        var issue = InventoryTransaction.Create(
            InventoryTransactionType.Issue, _itemId, _warehouseId, 5m,
            lotNumber: "LOT-A", stockLotId: lotId, stockStatus: StockStatus.Available);
        await _fixture.UnitOfWork.Repository<InventoryTransaction>().AddAsync(issue, CancellationToken.None);
        await StockBalanceProjector.ApplyAsync(_fixture.DbContext, issue, CancellationToken.None);
        await _fixture.UnitOfWork.SaveChangesAsync(CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var id = await RaiseRecallAsync();
        await ActivateHandler().Handle(new ActivateProductRecallCommand(id), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var recall = await _fixture.DbContext.ProductRecalls.AsNoTracking()
            .Include(r => r.Lots).SingleAsync(r => r.Id == id);
        Assert.Single(recall.Lots);
        Assert.Equal(0m, recall.Lots.Single().QuantityBlocked);
    }

    [Fact]
    public async Task Activate_IsRefusedTwice()
    {
        await ReceiveLotAsync("LOT-A", 10m);
        var id = await RaiseRecallAsync();

        await ActivateHandler().Handle(new ActivateProductRecallCommand(id), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await ActivateHandler().Handle(new ActivateProductRecallCommand(id), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Recall.NotDraft", result.FirstError.Code);
        Assert.Equal(10m, await BalanceAsync(StockStatus.RecallHold));
    }

    [Fact]
    public async Task Cancel_ReleasesTheHeldStockAndClearsTheLotFlag()
    {
        var lotId = await ReceiveLotAsync("LOT-A", 10m);
        var id = await RaiseRecallAsync();

        await ActivateHandler().Handle(new ActivateProductRecallCommand(id), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.True((await CancelHandler().Handle(new CancelProductRecallCommand(id), CancellationToken.None)).IsSuccess);

        Assert.Equal(10m, await BalanceAsync(StockStatus.Available));
        Assert.Equal(0m, await BalanceAsync(StockStatus.RecallHold));

        var lot = await _fixture.DbContext.StockLots.AsNoTracking().SingleAsync(l => l.Id == lotId);
        Assert.False(lot.IsRecallBlocked);
    }

    [Fact]
    public async Task Cancel_ReleasesEveryLotWhenSeveralWereBlocked()
    {
        // Withdrawal fetches lots and balances in one query each rather than per lot. A single-lot
        // recall would pass either way, so the batching is only actually exercised here.
        var lotA = await ReceiveLotAsync("LOT-A", 4m);
        var lotB = await ReceiveLotAsync("LOT-B", 6m);
        var lotC = await ReceiveLotAsync("LOT-C", 5m);
        var id = await RaiseRecallAsync();

        await ActivateHandler().Handle(new ActivateProductRecallCommand(id), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.Equal(15m, await BalanceAsync(StockStatus.RecallHold));

        Assert.True((await CancelHandler().Handle(new CancelProductRecallCommand(id), CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.Equal(15m, await BalanceAsync(StockStatus.Available));
        Assert.Equal(0m, await BalanceAsync(StockStatus.RecallHold));

        var lots = await _fixture.DbContext.StockLots.AsNoTracking()
            .Where(l => l.Id == lotA || l.Id == lotB || l.Id == lotC)
            .ToListAsync();

        Assert.Equal(3, lots.Count);
        Assert.All(lots, l => Assert.False(l.IsRecallBlocked));
    }

    [Fact]
    public async Task Close_DoesNotReleaseTheHeldStock()
    {
        await ReceiveLotAsync("LOT-A", 10m);
        var id = await RaiseRecallAsync();

        await ActivateHandler().Handle(new ActivateProductRecallCommand(id), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.True((await CloseHandler().Handle(
            new CloseProductRecallCommand(id, "All affected units returned to the manufacturer."),
            CancellationToken.None)).IsSuccess);

        // Closed means accounted for, not usable again.
        Assert.Equal(10m, await BalanceAsync(StockStatus.RecallHold));
        Assert.Equal(0m, await BalanceAsync(StockStatus.Available));
    }

    [Fact]
    public async Task Close_IsRefusedOnADraftRecall()
    {
        await ReceiveLotAsync("LOT-A", 10m);
        var id = await RaiseRecallAsync();

        var result = await CloseHandler().Handle(new CloseProductRecallCommand(id, null), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Recall.CannotClose", result.FirstError.Code);
    }

    [Fact]
    public async Task Impact_ListsThePatientsWhoAlreadyReceivedTheBatch()
    {
        var lotId = await ReceiveLotAsync("LOT-A", 10m);

        var patientId = Guid.NewGuid();
        var consumption = GreenLand.Domain.Entities.Inventory.PatientConsumption.Create(
            _itemId, 2m, _uomId, _warehouseId, _clock.UtcNow.AddDays(-1), ConsumptionSource.Emr,
            patientId: patientId, stockLotId: lotId, lotNumber: "LOT-A");
        _fixture.DbContext.PatientConsumptions.Add(consumption);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var id = await RaiseRecallAsync();
        await ActivateHandler().Handle(new ActivateProductRecallCommand(id), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await new GetRecallImpactQueryHandler(_fixture.DbContext)
            .Handle(new GetRecallImpactQuery(id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var affected = Assert.Single(result.Value.AffectedPatients);
        Assert.Equal(patientId, affected.PatientId);
        Assert.Equal("LOT-A", affected.LotNumber);
        Assert.Equal(2m, affected.Quantity);
    }

    [Fact]
    public async Task Impact_ExcludesConsumptionThatNamesNoPatient()
    {
        var lotId = await ReceiveLotAsync("LOT-A", 10m);

        var floorStock = GreenLand.Domain.Entities.Inventory.PatientConsumption.Create(
            _itemId, 3m, _uomId, _warehouseId, _clock.UtcNow.AddDays(-1), ConsumptionSource.OperatingRoom,
            stockLotId: lotId, lotNumber: "LOT-A");
        _fixture.DbContext.PatientConsumptions.Add(floorStock);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var id = await RaiseRecallAsync();
        await ActivateHandler().Handle(new ActivateProductRecallCommand(id), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await new GetRecallImpactQueryHandler(_fixture.DbContext)
            .Handle(new GetRecallImpactQuery(id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value.AffectedPatients);
    }

    [Fact]
    public async Task List_FiltersByStatusAndClassification()
    {
        await ReceiveLotAsync("LOT-A", 10m);
        var active = await RaiseRecallAsync();
        await ActivateHandler().Handle(new ActivateProductRecallCommand(active), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        await CreateHandler().Handle(
            new CreateProductRecallCommand(
                _itemId, RecallSource.Supplier, RecallClassification.ClassIII,
                "Labelling error, no safety impact."),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = new ListProductRecallsQueryHandler(_fixture.DbContext);

        var byStatus = await handler.Handle(
            new ListProductRecallsQuery(Status: ProductRecallStatus.Active), CancellationToken.None);
        Assert.True(byStatus.IsSuccess);
        Assert.Equal(active, Assert.Single(byStatus.Value.Items).Id);

        var byClass = await handler.Handle(
            new ListProductRecallsQuery(Classification: RecallClassification.ClassIII), CancellationToken.None);
        Assert.True(byClass.IsSuccess);
        Assert.Single(byClass.Value.Items);
    }

    /// <summary>
    /// The header figures the page used to sum over the rows it had loaded, labelled "(loaded)". The
    /// summary answers over every recall the filters match, so the page can stop hedging.
    /// </summary>
    [Fact]
    public async Task Summary_SumsEveryMatchingRecall_NotOnlyAPage()
    {
        // Three activated recalls, each raised after one more lot (10, 20, 30) reached the shelf; one more left
        // in draft; one cancelled. A recall names every lot of its item, so the later ones carry the earlier,
        // already-emptied lots too: 1 + 2 + 3 batches, but only 60 units blocked.
        foreach (var (lot, quantity) in new[] { ("LOT-A", 10m), ("LOT-B", 20m), ("LOT-C", 30m) })
        {
            await ReceiveLotAsync(lot, quantity);
            var id = await RaiseRecallAsync();
            Assert.True((await ActivateHandler().Handle(new ActivateProductRecallCommand(id), CancellationToken.None)).IsSuccess);
            _fixture.DbContext.ChangeTracker.Clear();
        }

        await RaiseRecallAsync();
        var cancelled = await RaiseRecallAsync();
        await CancelHandler().Handle(new CancelProductRecallCommand(cancelled), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = new GetRecallSummaryQueryHandler(_fixture.DbContext);

        var all = await handler.Handle(new GetRecallSummaryQuery(), CancellationToken.None);
        Assert.True(all.IsSuccess);
        Assert.Equal(5, all.Value.TotalRecalls);
        Assert.Equal(3, all.Value.OpenRecalls);
        Assert.Equal(60m, all.Value.QuantityBlocked);
        Assert.Equal(6, all.Value.BatchesAffected);

        // The same filters as the list: a status filter narrows the totals the same way it narrows the rows.
        var active = await handler.Handle(new GetRecallSummaryQuery(Status: ProductRecallStatus.Active), CancellationToken.None);
        Assert.Equal(3, active.Value.TotalRecalls);
        Assert.Equal(60m, active.Value.QuantityBlocked);

        var draft = await handler.Handle(new GetRecallSummaryQuery(Status: ProductRecallStatus.Draft), CancellationToken.None);
        Assert.Equal(1, draft.Value.TotalRecalls);
        Assert.Equal(0, draft.Value.OpenRecalls);
        Assert.Equal(0m, draft.Value.QuantityBlocked);
        Assert.Equal(0, draft.Value.BatchesAffected);

        // And it agrees with the list walked to the end for the same filters.
        var page = await new ListProductRecallsQueryHandler(_fixture.DbContext)
            .Handle(new ListProductRecallsQuery(PageSize: 100), CancellationToken.None);
        Assert.Equal(all.Value.TotalRecalls, page.Value.Items.Count);
        Assert.Equal(all.Value.QuantityBlocked, page.Value.Items.Sum(r => r.TotalQuantityBlocked));
        Assert.Equal(all.Value.BatchesAffected, page.Value.Items.Sum(r => r.AffectedLotCount));
    }

    // The HIS-158 closure-accounting tests live in ShortageAndRecallPipelineTests, not here: a
    // RecallFollowUp has real foreign keys (floor-stock line, ward, resolving user), so the only
    // place one can be PERSISTED is the pipeline world that dispenses a lot and generates the
    // follow-ups from it. This fixture can raise a recall but cannot give it anything to chase.

    public void Dispose() => _fixture.Dispose();
}
