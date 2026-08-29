using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Inventory.Disposals;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Inventory.Disposals;

/// <summary>
/// Covers the one rule that matters most in this aggregate: stock does not leave the balance until
/// the destruction has been authorized, and once it has left there is no way back (spec §21.2, §34).
/// </summary>
public class DisposalRequestTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeDateTimeProvider _clock = new();
    private readonly Guid _actorId = Guid.NewGuid();

    private readonly Guid _itemId;
    private readonly Guid _warehouseId;

    public DisposalRequestTests()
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

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private CreateDisposalRequestCommandHandler CreateHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _clock, _fixture.DocumentNumberGenerator,
            new FakeCurrentUserService { UserId = _actorId });

    private ApproveDisposalRequestCommandHandler ApproveHandler(Guid? approverId = null) =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _clock,
            new FakeCurrentUserService { UserId = approverId ?? Guid.NewGuid() });

    private RejectDisposalRequestCommandHandler RejectHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext);

    private RecordDisposalCommandHandler DisposeHandler(Guid? disposerId = null) =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _clock, _fixture.ConcurrencyLock,
            new FakeCurrentUserService { UserId = disposerId ?? _actorId });

    private CancelDisposalRequestCommandHandler CancelHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext);

    private async Task<decimal> BalanceAsync(StockStatus status) =>
        await _fixture.DbContext.StockBalances.AsNoTracking()
            .Where(b => b.ItemId == _itemId && b.WarehouseId == _warehouseId && b.StockStatus == status)
            .SumAsync(b => b.QuantityOnHand);

    /// <summary>Puts stock into a status so there is something for a disposal to destroy.</summary>
    private async Task StockAsync(decimal quantity, StockStatus status)
    {
        var receipt = InventoryTransaction.Create(
            InventoryTransactionType.Receipt, _itemId, _warehouseId, quantity, stockStatus: status);

        await _fixture.UnitOfWork.Repository<InventoryTransaction>().AddAsync(receipt, CancellationToken.None);
        await StockBalanceProjector.ApplyAsync(_fixture.DbContext, receipt, CancellationToken.None);
        await _fixture.UnitOfWork.SaveChangesAsync(CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private async Task<Guid> RequestAsync(decimal quantity = 5m, StockStatus source = StockStatus.Quarantine)
    {
        var result = await CreateHandler().Handle(
            new CreateDisposalRequestCommand(
                _itemId, quantity, _warehouseId, DisposalReason.Expired, DisposalMethod.PharmaceuticalWaste,
                "Past expiry, quarantined at the last stock check.", SourceStockStatus: source),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();
        return result.Value;
    }

    [Fact]
    public async Task Create_LeavesTheBalanceUntouched()
    {
        await StockAsync(10m, StockStatus.Quarantine);
        await RequestAsync();

        Assert.Equal(10m, await BalanceAsync(StockStatus.Quarantine));
    }

    [Fact]
    public async Task Create_RefusesMoreThanIsHeldInTheStatedStatus()
    {
        await StockAsync(3m, StockStatus.Quarantine);

        var result = await CreateHandler().Handle(
            new CreateDisposalRequestCommand(
                _itemId, 5m, _warehouseId, DisposalReason.Expired, DisposalMethod.PharmaceuticalWaste,
                "Past expiry."),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Disposal.InsufficientStock", result.FirstError.Code);
    }

    [Fact]
    public async Task Create_DoesNotCountStockHeldInADifferentStatus()
    {
        // 10 available, nothing quarantined -- a quarantine disposal must not draw on available stock.
        await StockAsync(10m, StockStatus.Available);

        var result = await CreateHandler().Handle(
            new CreateDisposalRequestCommand(
                _itemId, 1m, _warehouseId, DisposalReason.Expired, DisposalMethod.PharmaceuticalWaste,
                "Past expiry.", SourceStockStatus: StockStatus.Quarantine),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Disposal.InsufficientStock", result.FirstError.Code);
    }

    [Fact]
    public async Task Dispose_IsRefusedWhileTheRequestIsUnapproved()
    {
        await StockAsync(10m, StockStatus.Quarantine);
        var id = await RequestAsync();

        var result = await DisposeHandler().Handle(new RecordDisposalCommand(id), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Disposal.NotApproved", result.FirstError.Code);
        Assert.Equal(10m, await BalanceAsync(StockStatus.Quarantine));
    }

    [Fact]
    public async Task Dispose_IsRefusedAfterRejection()
    {
        await StockAsync(10m, StockStatus.Quarantine);
        var id = await RequestAsync();

        Assert.True((await RejectHandler().Handle(
            new RejectDisposalRequestCommand(id, "Batch is still within its extended shelf life."),
            CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await DisposeHandler().Handle(new RecordDisposalCommand(id), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Disposal.NotApproved", result.FirstError.Code);
        Assert.Equal(10m, await BalanceAsync(StockStatus.Quarantine));
    }

    [Fact]
    public async Task ApprovedDisposal_PostsDisposalOutFromTheSourceStatus()
    {
        await StockAsync(10m, StockStatus.Quarantine);
        var id = await RequestAsync(5m);

        Assert.True((await ApproveHandler().Handle(new ApproveDisposalRequestCommand(id), CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.True((await DisposeHandler().Handle(new RecordDisposalCommand(id), CancellationToken.None)).IsSuccess);

        Assert.Equal(5m, await BalanceAsync(StockStatus.Quarantine));
        Assert.Equal(0m, await BalanceAsync(StockStatus.Available));

        var transaction = await _fixture.DbContext.InventoryTransactions.AsNoTracking()
            .SingleAsync(t => t.Type == InventoryTransactionType.DisposalOut);
        Assert.Equal(5m, transaction.Quantity);
        Assert.Equal(StockStatus.Quarantine, transaction.StockStatus);
    }

    [Fact]
    public async Task Dispose_RecordsTheDestructionEvidenceAndLinksTheLedgerEntry()
    {
        await StockAsync(10m, StockStatus.Quarantine);
        var id = await RequestAsync();

        await ApproveHandler().Handle(new ApproveDisposalRequestCommand(id), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var witnessId = Guid.NewGuid();
        Assert.True((await DisposeHandler().Handle(
            new RecordDisposalCommand(id, witnessId, "COD-2026-0041"), CancellationToken.None)).IsSuccess);

        var disposal = await _fixture.DbContext.DisposalRequests.AsNoTracking().SingleAsync(d => d.Id == id);
        Assert.Equal(DisposalRequestStatus.Disposed, disposal.Status);
        Assert.Equal(witnessId, disposal.WitnessedByUserId);
        Assert.Equal("COD-2026-0041", disposal.DestructionCertificateReference);
        Assert.NotNull(disposal.PostedTransactionId);
        Assert.NotNull(disposal.DisposedAt);
    }

    [Fact]
    public async Task Dispose_RefusesAWitnessWhoIsAlsoTheDisposer()
    {
        await StockAsync(10m, StockStatus.Quarantine);
        var id = await RequestAsync();

        await ApproveHandler().Handle(new ApproveDisposalRequestCommand(id), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var disposerId = Guid.NewGuid();
        var result = await DisposeHandler(disposerId).Handle(
            new RecordDisposalCommand(id, disposerId, "COD-2026-0042"), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Disposal.InvalidEvidence", result.FirstError.Code);
    }

    [Fact]
    public async Task Dispose_RefusesWhenTheApprovedStockHasSinceMoved()
    {
        await StockAsync(5m, StockStatus.Quarantine);
        var id = await RequestAsync(5m);

        await ApproveHandler().Handle(new ApproveDisposalRequestCommand(id), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        // The quarantined stock is released back to available while the approval sits.
        var release = InventoryTransaction.Create(
            InventoryTransactionType.StatusChangeOut, _itemId, _warehouseId, 5m, stockStatus: StockStatus.Quarantine);
        await _fixture.UnitOfWork.Repository<InventoryTransaction>().AddAsync(release, CancellationToken.None);
        await StockBalanceProjector.ApplyAsync(_fixture.DbContext, release, CancellationToken.None);
        await _fixture.UnitOfWork.SaveChangesAsync(CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await DisposeHandler().Handle(new RecordDisposalCommand(id), CancellationToken.None);

        Assert.True(result.IsFailure);

        // Distinct from the creation-time code: the request was satisfiable when it was raised, and
        // the stock moved afterwards. A caller has to be able to tell a race from a mistake.
        Assert.Equal("Disposal.StockNoLongerAvailable", result.FirstError.Code);
    }

    [Fact]
    public async Task DisposedRequest_CannotBeCancelled()
    {
        await StockAsync(10m, StockStatus.Quarantine);
        var id = await RequestAsync();

        await ApproveHandler().Handle(new ApproveDisposalRequestCommand(id), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();
        await DisposeHandler().Handle(new RecordDisposalCommand(id), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CancelHandler().Handle(new CancelDisposalRequestCommand(id), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Disposal.CannotCancel", result.FirstError.Code);
    }

    [Fact]
    public async Task DisposedRequest_CannotBeDisposedTwice()
    {
        await StockAsync(20m, StockStatus.Quarantine);
        var id = await RequestAsync(5m);

        await ApproveHandler().Handle(new ApproveDisposalRequestCommand(id), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();
        await DisposeHandler().Handle(new RecordDisposalCommand(id), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await DisposeHandler().Handle(new RecordDisposalCommand(id), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Disposal.NotApproved", result.FirstError.Code);

        // Still only one write-off, not two.
        Assert.Equal(15m, await BalanceAsync(StockStatus.Quarantine));
    }

    [Fact]
    public async Task Cancel_IsAllowedBeforeDestruction()
    {
        await StockAsync(10m, StockStatus.Quarantine);
        var id = await RequestAsync();

        Assert.True((await CancelHandler().Handle(new CancelDisposalRequestCommand(id), CancellationToken.None)).IsSuccess);

        var disposal = await _fixture.DbContext.DisposalRequests.AsNoTracking().SingleAsync(d => d.Id == id);
        Assert.Equal(DisposalRequestStatus.Cancelled, disposal.Status);
        Assert.Equal(10m, await BalanceAsync(StockStatus.Quarantine));
    }

    [Fact]
    public async Task Approve_IsRefusedOnACancelledRequest()
    {
        await StockAsync(10m, StockStatus.Quarantine);
        var id = await RequestAsync();

        await CancelHandler().Handle(new CancelDisposalRequestCommand(id), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await ApproveHandler().Handle(new ApproveDisposalRequestCommand(id), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Disposal.CannotApprove", result.FirstError.Code);
    }

    [Fact]
    public async Task List_FiltersByStatusAndReason()
    {
        await StockAsync(20m, StockStatus.Quarantine);
        var expired = await RequestAsync(2m);
        await CreateHandler().Handle(
            new CreateDisposalRequestCommand(
                _itemId, 3m, _warehouseId, DisposalReason.Damaged, DisposalMethod.GeneralWaste,
                "Crushed in transit."),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = new ListDisposalRequestsQueryHandler(_fixture.DbContext);

        var byReason = await handler.Handle(
            new ListDisposalRequestsQuery(Reason: DisposalReason.Damaged), CancellationToken.None);
        Assert.True(byReason.IsSuccess);
        Assert.Single(byReason.Value.Items);

        var submitted = await handler.Handle(
            new ListDisposalRequestsQuery(Status: DisposalRequestStatus.Submitted), CancellationToken.None);
        Assert.True(submitted.IsSuccess);
        Assert.Equal(2, submitted.Value.Items.Count);
        Assert.Contains(submitted.Value.Items, d => d.Id == expired);
    }

    public void Dispose() => _fixture.Dispose();
}
