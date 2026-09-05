using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Inventory.Returns;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Inventory.Returns;

/// <summary>
/// Covers each return type posting the right ledger effect, disposition routing stock to the right
/// status, and the original issue surviving untouched (spec §20.2, §34).
/// </summary>
public class ReturnTransactionTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeDateTimeProvider _clock = new();

    private readonly Guid _itemId;
    private readonly Guid _warehouseId;

    public ReturnTransactionTests()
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

    private CreateReturnCommandHandler CreateHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _clock, _fixture.ConcurrencyLock,
            _fixture.DocumentNumberGenerator, new FakeCurrentUserService { UserId = Guid.NewGuid() });

    private PostReturnCommandHandler PostHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _clock, _fixture.ConcurrencyLock);

    private async Task<decimal> BalanceAsync(StockStatus status) =>
        await _fixture.DbContext.StockBalances.AsNoTracking()
            .Where(b => b.ItemId == _itemId && b.WarehouseId == _warehouseId && b.StockStatus == status)
            .SumAsync(b => b.QuantityOnHand);

    /// <summary>Issues stock so there is an original movement for a return to reverse.</summary>
    private async Task<Guid> IssueAsync(decimal quantity)
    {
        var receipt = InventoryTransaction.Create(
            InventoryTransactionType.Receipt, _itemId, _warehouseId, quantity + 10m, stockStatus: StockStatus.Available);

        var issue = InventoryTransaction.Create(
            InventoryTransactionType.Issue, _itemId, _warehouseId, quantity, stockStatus: StockStatus.Available);

        foreach (var transaction in new[] { receipt, issue })
        {
            await _fixture.UnitOfWork.Repository<InventoryTransaction>().AddAsync(transaction, CancellationToken.None);
            await StockBalanceProjector.ApplyAsync(_fixture.DbContext, transaction, CancellationToken.None);
        }

        await _fixture.UnitOfWork.SaveChangesAsync(CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        return issue.Id;
    }

    [Fact]
    public async Task SealedReturn_GoesStraightBackToAvailable()
    {
        var issueId = await IssueAsync(4m);

        var result = await CreateHandler().Handle(
            new CreateReturnCommand(
                ReturnType.DepartmentToWarehouse, _itemId, 4m, _warehouseId, "Ward over-ordered.",
                Condition: ReturnedCondition.SealedUnopened, SourceTransactionId: issueId, PostImmediately: true),
            CancellationToken.None);

        Assert.True(result.IsSuccess);

        // 14 received, 4 issued, 4 back.
        Assert.Equal(14m, await BalanceAsync(StockStatus.Available));
    }

    [Fact]
    public async Task OpenedReturn_DefaultsToQuarantineRatherThanAvailable()
    {
        await IssueAsync(4m);

        var result = await CreateHandler().Handle(
            new CreateReturnCommand(
                ReturnType.PatientUnused, _itemId, 2m, _warehouseId, "Opened but unused.",
                Condition: ReturnedCondition.OpenedUnused, PostImmediately: true),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2m, await BalanceAsync(StockStatus.Quarantine));
        Assert.Equal(10m, await BalanceAsync(StockStatus.Available));
    }

    [Fact]
    public async Task ExpiredReturn_DefaultsToDisposalStatus()
    {
        await IssueAsync(4m);

        var result = await CreateHandler().Handle(
            new CreateReturnCommand(
                ReturnType.PharmacyReturn, _itemId, 3m, _warehouseId, "Expired on the ward.",
                Condition: ReturnedCondition.Expired, PostImmediately: true),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(3m, await BalanceAsync(StockStatus.Damaged));
    }

    [Fact]
    public async Task ForcingAnOpenedItemBackToAvailable_IsRejected()
    {
        await IssueAsync(4m);

        var result = await CreateHandler().Handle(
            new CreateReturnCommand(
                ReturnType.PatientUnused, _itemId, 2m, _warehouseId, "Looks fine to me.",
                Condition: ReturnedCondition.OpenedUnused, Disposition: ReturnDisposition.ReturnToAvailable),
            CancellationToken.None);

        // Restocking a compromised item on a caller's say-so is exactly what the guard prevents.
        Assert.True(result.IsFailure);
        Assert.Equal("Return.Invalid", result.FirstError.Code);
    }

    [Fact]
    public async Task ForcingAnExpiredItemBackToAvailable_IsRejected()
    {
        await IssueAsync(4m);

        var result = await CreateHandler().Handle(
            new CreateReturnCommand(
                ReturnType.PharmacyReturn, _itemId, 2m, _warehouseId, "Still looks usable.",
                Condition: ReturnedCondition.Expired, Disposition: ReturnDisposition.ReturnToAvailable),
            CancellationToken.None);

        Assert.True(result.IsFailure);
    }

    [Fact]
    public async Task RemainBlockedDisposition_LandsInRecallHold()
    {
        await IssueAsync(4m);

        var result = await CreateHandler().Handle(
            new CreateReturnCommand(
                ReturnType.DepartmentToWarehouse, _itemId, 2m, _warehouseId, "Part of a recalled batch.",
                Condition: ReturnedCondition.Unknown, Disposition: ReturnDisposition.RemainBlocked,
                PostImmediately: true),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2m, await BalanceAsync(StockStatus.RecallHold));
    }

    [Fact]
    public async Task PostingAReturn_LeavesTheOriginalIssueUntouched()
    {
        var issueId = await IssueAsync(4m);

        await CreateHandler().Handle(
            new CreateReturnCommand(
                ReturnType.DepartmentToWarehouse, _itemId, 4m, _warehouseId, "Returned unused.",
                Condition: ReturnedCondition.SealedUnopened, SourceTransactionId: issueId, PostImmediately: true),
            CancellationToken.None);

        // The original issue is still there exactly as posted -- a correction, not a cover-up.
        var issue = await _fixture.DbContext.InventoryTransactions.AsNoTracking().FirstAsync(t => t.Id == issueId);
        Assert.Equal(InventoryTransactionType.Issue, issue.Type);
        Assert.Equal(4m, issue.Quantity);

        // And a separate inbound entry records the return.
        var returnLeg = await _fixture.DbContext.InventoryTransactions.AsNoTracking()
            .Where(t => t.Type == InventoryTransactionType.ReturnIn)
            .FirstAsync();

        Assert.Equal(4m, returnLeg.Quantity);
    }

    [Fact]
    public async Task CreateWithoutPosting_MovesNothing()
    {
        await IssueAsync(4m);

        var result = await CreateHandler().Handle(
            new CreateReturnCommand(
                ReturnType.DepartmentToWarehouse, _itemId, 4m, _warehouseId, "Awaiting inspection.",
                Condition: ReturnedCondition.SealedUnopened),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(10m, await BalanceAsync(StockStatus.Available));

        var stored = await _fixture.DbContext.ReturnTransactions.AsNoTracking().FirstAsync(r => r.Id == result.Value);
        Assert.Equal(ReturnTransactionStatus.Draft, stored.Status);
    }

    [Fact]
    public async Task PostingSeparately_AppliesTheLedgerEffect()
    {
        await IssueAsync(4m);

        var created = await CreateHandler().Handle(
            new CreateReturnCommand(
                ReturnType.DepartmentToWarehouse, _itemId, 4m, _warehouseId, "Checked and sound.",
                Condition: ReturnedCondition.SealedUnopened),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var posted = await PostHandler().Handle(new PostReturnCommand(created.Value), CancellationToken.None);

        Assert.True(posted.IsSuccess);
        Assert.Equal(14m, await BalanceAsync(StockStatus.Available));

        var stored = await _fixture.DbContext.ReturnTransactions.AsNoTracking().FirstAsync(r => r.Id == created.Value);
        Assert.Equal(ReturnTransactionStatus.Posted, stored.Status);
        Assert.NotNull(stored.PostedTransactionId);
    }

    [Fact]
    public async Task PostingTwice_IsRejected()
    {
        await IssueAsync(4m);

        var created = await CreateHandler().Handle(
            new CreateReturnCommand(
                ReturnType.DepartmentToWarehouse, _itemId, 4m, _warehouseId, "Returned.",
                Condition: ReturnedCondition.SealedUnopened, PostImmediately: true),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var second = await PostHandler().Handle(new PostReturnCommand(created.Value), CancellationToken.None);

        Assert.True(second.IsFailure);
        Assert.Equal("Return.NotDraft", second.FirstError.Code);
    }

    [Fact]
    public async Task CancellingAPostedReturn_IsRejected()
    {
        await IssueAsync(4m);

        var created = await CreateHandler().Handle(
            new CreateReturnCommand(
                ReturnType.DepartmentToWarehouse, _itemId, 4m, _warehouseId, "Returned.",
                Condition: ReturnedCondition.SealedUnopened, PostImmediately: true),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = new CancelReturnCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);
        var result = await handler.Handle(new CancelReturnCommand(created.Value), CancellationToken.None);

        // The stock has physically moved; undoing it means another movement, not deleting the record.
        Assert.True(result.IsFailure);
        Assert.Equal("Return.CannotCancel", result.FirstError.Code);
    }

    [Fact]
    public async Task LotTracking_IsPreservedThroughTheReturn()
    {
        var lot = StockLot.Create(_itemId, "LOT-R1", new DateOnly(2027, 6, 1));
        _fixture.DbContext.StockLots.Add(lot);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        await IssueAsync(4m);

        var result = await CreateHandler().Handle(
            new CreateReturnCommand(
                ReturnType.DepartmentToWarehouse, _itemId, 2m, _warehouseId, "Returned sealed.",
                Condition: ReturnedCondition.SealedUnopened, StockLotId: lot.Id, PostImmediately: true),
            CancellationToken.None);

        Assert.True(result.IsSuccess);

        // Custody trace survives: the returned quantity is still attributed to its batch.
        var returnLeg = await _fixture.DbContext.InventoryTransactions.AsNoTracking()
            .Where(t => t.Type == InventoryTransactionType.ReturnIn)
            .FirstAsync();

        Assert.Equal(lot.Id, returnLeg.StockLotId);
        Assert.Equal("LOT-R1", returnLeg.LotNumber);
    }

    [Fact]
    public async Task CreateWithoutAReason_IsRejected()
    {
        await IssueAsync(4m);

        var result = await CreateHandler().Handle(
            new CreateReturnCommand(
                ReturnType.Other, _itemId, 1m, _warehouseId, "   ", Condition: ReturnedCondition.SealedUnopened),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Return.Invalid", result.FirstError.Code);
    }

    [Fact]
    public async Task List_ReturnsRowsWithTotal()
    {
        // There was no coverage of the list query at all, which is how a handler that threw on every
        // request reached production. The count used to run over the projected DTO -- a select over
        // two joins -- and Npgsql could not translate it, so every returns request 500'd while these
        // SQLite tests stayed green.
        var issueId = await IssueAsync(4m);

        await CreateHandler().Handle(
            new CreateReturnCommand(
                ReturnType.DepartmentToWarehouse, _itemId, 2m, _warehouseId, "Ward over-ordered.",
                Condition: ReturnedCondition.SealedUnopened, SourceTransactionId: issueId),
            CancellationToken.None);

        var result = await new ListReturnsQueryHandler(_fixture.DbContext)
            .Handle(new ListReturnsQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value.Items);
        Assert.Equal(1, result.Value.TotalCount);

        // The projection still runs: a row carries its joined item and warehouse names, which is the
        // thing that would break if the filtering and the projection were wired up wrongly.
        Assert.Equal("ITEM1", result.Value.Items[0].ItemCode);
        Assert.Equal("Warehouse One", result.Value.Items[0].WarehouseName);
    }

    [Fact]
    public async Task List_TotalReflectsStatusFilter()
    {
        // The status-filtered call is the one the KPI tiles make, three times per page load.
        var issueId = await IssueAsync(6m);

        await CreateHandler().Handle(
            new CreateReturnCommand(
                ReturnType.DepartmentToWarehouse, _itemId, 2m, _warehouseId, "Draft one.",
                Condition: ReturnedCondition.SealedUnopened, SourceTransactionId: issueId),
            CancellationToken.None);

        var drafts = await new ListReturnsQueryHandler(_fixture.DbContext)
            .Handle(new ListReturnsQuery(Status: ReturnTransactionStatus.Draft), CancellationToken.None);

        var posted = await new ListReturnsQueryHandler(_fixture.DbContext)
            .Handle(new ListReturnsQuery(Status: ReturnTransactionStatus.Posted), CancellationToken.None);

        Assert.Equal(1, drafts.Value.TotalCount);
        Assert.Equal(0, posted.Value.TotalCount);
    }

    public void Dispose() => _fixture.Dispose();
}
