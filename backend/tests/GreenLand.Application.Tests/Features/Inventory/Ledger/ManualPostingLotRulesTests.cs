using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Inventory.Ledger.Commands.PostInventoryTransaction;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Inventory.Ledger;

/// <summary>
/// The manual ledger page obeys the same lot rules as picking (HIS-046). An outbound posting that
/// names a lot draws only from a lot that exists, from stock that is Available at that warehouse,
/// and not past expiry -- unless a caller with the issue-expired permission writes down why.
/// Before this the only check was the item's warehouse total: a quarantined or recalled lot could
/// be issued by name, an expired one too, and a typo'd lot number quietly became a new batch with
/// a negative balance.
/// </summary>
public class ManualPostingLotRulesTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _user = new() { UserId = Guid.NewGuid(), GrantedPermissions = ["inventory:ledger:write"] };
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 9, 12, 12, 0, 0, TimeSpan.Zero));

    private readonly Guid _itemId;
    private readonly Guid _warehouseId;

    public ManualPostingLotRulesTests()
    {
        var category = ItemCategory.Create("CAT1", "Category 1");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var item = Item.Create("ITEM1", "Item One", category.Id, uom.Id);
        var warehouse = Warehouse.Create("WH1", "Warehouse One");

        _fixture.DbContext.AddRange(category, uom, item, warehouse);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _itemId = item.Id;
        _warehouseId = warehouse.Id;
    }

    private PostInventoryTransactionCommandHandler Handler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _fixture.ConcurrencyLock, _user, _clock);

    private async Task<Guid> ReceiveAsync(string lotNumber, decimal quantity, DateOnly? expiry = null)
    {
        var result = await Handler().Handle(
            new PostInventoryTransactionCommand(InventoryTransactionType.Receipt, _itemId, _warehouseId, quantity, null, null, null, lotNumber, expiry),
            CancellationToken.None);
        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();
        return result.Value;
    }

    private Task<Result<Guid>> IssueAsync(string lotNumber, decimal quantity, string? overrideReason = null) =>
        Handler().Handle(
            new PostInventoryTransactionCommand(InventoryTransactionType.Issue, _itemId, _warehouseId, quantity, null, null, null, lotNumber, null, null, overrideReason),
            CancellationToken.None);

    [Fact]
    public async Task IssuingFromALotThatDoesNotExist_IsRefused_AndCreatesNoLot()
    {
        await ReceiveAsync("LOT-A", 10m);

        var result = await IssueAsync("LOT-A-TYPO", 1m);

        Assert.True(result.IsFailure);
        Assert.Equal("InventoryTransaction.LotNotFound", result.FirstError.Code);
        Assert.Equal(["LOT-A"], await _fixture.DbContext.StockLots.Select(l => l.LotNumber).ToListAsync());
    }

    [Fact]
    public async Task IssuingMoreThanTheLotHoldsAtTheWarehouse_IsRefused_EvenWhenTheItemTotalCovers()
    {
        await ReceiveAsync("LOT-A", 10m);
        await ReceiveAsync("LOT-B", 10m);

        // Item total is 20; lot A has 10.
        var result = await IssueAsync("LOT-A", 15m);

        Assert.True(result.IsFailure);
        Assert.Equal("InventoryTransaction.InsufficientStock", result.FirstError.Code);
        Assert.Contains("lot LOT-A", result.FirstError.Message);
    }

    [Fact]
    public async Task IssuingFromAQuarantinedLot_IsRefused_WithTheStatusNamed()
    {
        await ReceiveAsync("LOT-Q", 10m);
        // Move the lot's stock out of Available the way quarantine does: a status swap on the ledger.
        var lotId = await _fixture.DbContext.StockLots.Where(l => l.LotNumber == "LOT-Q").Select(l => l.Id).SingleAsync();
        var outLeg = InventoryTransaction.Create(InventoryTransactionType.StatusChangeOut, _itemId, _warehouseId, 10m, stockLotId: lotId, lotNumber: "LOT-Q", stockStatus: StockStatus.Available);
        var inLeg = InventoryTransaction.Create(InventoryTransactionType.StatusChangeIn, _itemId, _warehouseId, 10m, stockLotId: lotId, lotNumber: "LOT-Q", stockStatus: StockStatus.Quarantine);
        _fixture.DbContext.InventoryTransactions.AddRange(outLeg, inLeg);
        await StockBalanceProjector.ApplyAsync(_fixture.DbContext, outLeg, CancellationToken.None);
        await StockBalanceProjector.ApplyAsync(_fixture.DbContext, inLeg, CancellationToken.None);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await IssueAsync("LOT-Q", 1m);

        Assert.True(result.IsFailure);
        Assert.Equal("InventoryTransaction.LotNotAvailable", result.FirstError.Code);
        Assert.Contains("Quarantine", result.FirstError.Message);
    }

    [Fact]
    public async Task IssuingFromARecallBlockedLot_IsRefused()
    {
        await ReceiveAsync("LOT-R", 10m);
        var lot = await _fixture.DbContext.StockLots.SingleAsync(l => l.LotNumber == "LOT-R");
        lot.BlockForRecall();
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await IssueAsync("LOT-R", 1m);

        Assert.True(result.IsFailure);
        Assert.Equal("InventoryTransaction.LotNotAvailable", result.FirstError.Code);
        Assert.Contains("recall", result.FirstError.Message);
    }

    [Fact]
    public async Task IssuingFromAnExpiredLot_IsRefused_ThenAllowedWithThePermissionAndAReason()
    {
        await ReceiveAsync("LOT-X", 10m, expiry: new DateOnly(2026, 9, 1));

        var refused = await IssueAsync("LOT-X", 1m);
        Assert.True(refused.IsFailure);
        Assert.Equal("InventoryTransaction.LotExpired", refused.FirstError.Code);

        // A reason without the permission is not enough.
        var reasonOnly = await IssueAsync("LOT-X", 1m, "Clinical decision: last dose, pharmacist approved");
        Assert.Equal("InventoryTransaction.LotExpired", reasonOnly.FirstError.Code);

        // The permission without a reason is not enough either.
        _user.GrantedPermissions = ["inventory:ledger:write", PostInventoryTransactionCommand.IssueExpiredPermissionCode];
        var permissionOnly = await IssueAsync("LOT-X", 1m);
        Assert.Equal("InventoryTransaction.LotExpired", permissionOnly.FirstError.Code);

        var command = new PostInventoryTransactionCommand(
            InventoryTransactionType.Issue, _itemId, _warehouseId, 1m, null, null, null, "LOT-X", null, null,
            "Clinical decision: last dose, pharmacist approved");
        var overridden = await Handler().Handle(command, CancellationToken.None);

        Assert.True(overridden.IsSuccess);
        // The override is what the audit row says, not something buried in the payload.
        Assert.Contains("EXPIRED LOT OVERRIDE", command.Summary);
        Assert.Contains("pharmacist approved", command.Summary);
    }

    [Fact]
    public async Task AValidIssueFromALiveLot_StillPosts()
    {
        await ReceiveAsync("LOT-OK", 10m, expiry: new DateOnly(2027, 1, 1));

        var result = await IssueAsync("LOT-OK", 4m);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, await _fixture.DbContext.InventoryTransactions.CountAsync());
    }

    [Fact]
    public void AnOverrideReason_MustBeAReason()
    {
        var validator = new PostInventoryTransactionCommandValidator();
        var command = new PostInventoryTransactionCommand(InventoryTransactionType.Issue, _itemId, _warehouseId, 1m, null, null, null, "LOT", null, null, "because");

        Assert.False(validator.Validate(command).IsValid);
        Assert.True(validator.Validate(command with { OverrideReason = "Clinical decision documented in the chart" }).IsValid);
        Assert.True(validator.Validate(command with { OverrideReason = null }).IsValid);
    }

    public void Dispose() => _fixture.Dispose();
}
