using GreenLand.Application.Common.Integration;
using GreenLand.Application.Features.Billing.InventoryPosting;
using GreenLand.Application.Features.Inventory.Integration;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace GreenLand.Application.Tests.Features.Billing.InventoryPosting;

/// <summary>
/// The seam between inventory and finance, which until now terminated in mid-air: the outbox
/// published every costed movement and nothing subscribed, so no stock movement ever reached the
/// general ledger.
///
/// The assertions here are deliberately about what was *posted*, not about what was published. That
/// an event is raised was already true of all forty-odd inventory events and proved nothing.
/// </summary>
public class InventoryCostToJournalHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly RecordingSender _sender = new();

    private readonly Guid _assetAccountId;
    private readonly Guid _grniAccountId;
    private readonly Guid _expenseAccountId;
    private readonly Guid _itemId = Guid.NewGuid();
    private readonly Guid _warehouseId = Guid.NewGuid();

    public InventoryCostToJournalHandlerTests()
    {
        var asset = Account.Create("1300", "Inventory", AccountType.Asset, isPostingAccount: true);
        var grni = Account.Create("2110", "Goods received not invoiced", AccountType.Liability, isPostingAccount: true);
        var expense = Account.Create("5100", "Medical supplies consumed", AccountType.Expense, isPostingAccount: true);

        _fixture.DbContext.Accounts.AddRange(asset, grni, expense);

        _assetAccountId = asset.Id;
        _grniAccountId = grni.Id;
        _expenseAccountId = expense.Id;

        var year = FiscalYear.Create("FY2026", "2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        _fixture.DbContext.FiscalYears.Add(year);

        var period = FiscalPeriod.Create(year.Id, "2026-09", new DateOnly(2026, 9, 1), new DateOnly(2026, 9, 30));
        _fixture.DbContext.FiscalPeriods.Add(period);

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private void MapAccounts()
    {
        _fixture.DbContext.InventoryPostingAccountMaps.AddRange(
            InventoryPostingAccountMap.Create(InventoryPostingPurpose.InventoryAsset, _assetAccountId),
            InventoryPostingAccountMap.Create(InventoryPostingPurpose.GoodsReceivedNotInvoiced, _grniAccountId),
            InventoryPostingAccountMap.Create(InventoryPostingPurpose.ConsumptionExpense, _expenseAccountId));

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private InventoryCostToJournalHandler CreateHandler() =>
        new(_fixture.DbContext, _sender, new GreenLand.Persistence.Integration.InboxGuard(_fixture.DbContext, new FakeDateTimeProvider()),
            NullLogger<InventoryCostToJournalHandler>.Instance);

    private IntegrationEventNotification CostEvent(
        InventoryCostDirection direction, decimal quantity, decimal unitCost, Guid? eventId = null,
        string? currencyCode = "JOD")
    {
        var payload = new Dictionary<string, string>
        {
            ["warehouseId"] = _warehouseId.ToString(),
            ["quantity"] = quantity.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["unitCost"] = unitCost.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["resultingAverageUnitCost"] = unitCost.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["direction"] = direction.ToString(),
        };

        if (currencyCode is not null)
            payload["currencyCode"] = currencyCode;

        return new(new IntegrationEvent(
            eventId ?? Guid.NewGuid(),
            InventoryEventTypes.InventoryCostPosted,
            SchemaVersion: 1,
            OccurredAt: new DateTimeOffset(2026, 9, 15, 10, 0, 0, TimeSpan.Zero),
            AggregateType: "Item",
            AggregateId: _itemId,
            CorrelationId: Guid.NewGuid(),
            Payload: payload));
    }

    /// <summary>
    /// A purchase order's currency is optional deal terms, so a movement frequently carries none. The
    /// entry must then be booked in whichever currency finance marked as the base one -- not a
    /// literal that may not exist in this deployment's chart of currencies, which is what used to
    /// reject every such movement with JournalEntry.InvalidCurrency.
    /// </summary>
    [Fact]
    public async Task MovementWithNoCurrency_IsBookedInTheBaseCurrency()
    {
        MapAccounts();

        _fixture.DbContext.Currencies.AddRange(
            Currency.Create("EUR", "Euro", "E", 2, isBaseCurrency: false),
            Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true));
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        await CreateHandler().Handle(
            CostEvent(InventoryCostDirection.Received, 10m, 2.50m, currencyCode: null), CancellationToken.None);

        var entry = Assert.Single(_sender.JournalEntries);
        Assert.All(entry.Lines, l => Assert.Equal("USD", l.CurrencyCode));
    }

    [Fact]
    public async Task MovementWithItsOwnCurrency_KeepsIt()
    {
        MapAccounts();

        _fixture.DbContext.Currencies.Add(Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true));
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        await CreateHandler().Handle(
            CostEvent(InventoryCostDirection.Received, 10m, 2.50m, currencyCode: "EUR"), CancellationToken.None);

        var entry = Assert.Single(_sender.JournalEntries);
        Assert.All(entry.Lines, l => Assert.Equal("EUR", l.CurrencyCode));
    }

    [Fact]
    public async Task Receipt_DebitsInventoryAndCreditsGoodsReceivedNotInvoiced()
    {
        MapAccounts();

        await CreateHandler().Handle(CostEvent(InventoryCostDirection.Received, 10m, 2.50m), CancellationToken.None);

        var entry = Assert.Single(_sender.JournalEntries);
        Assert.Equal(new DateOnly(2026, 9, 15), entry.EntryDate);

        var debit = Assert.Single(entry.Lines, l => l.DebitAmount > 0);
        var credit = Assert.Single(entry.Lines, l => l.CreditAmount > 0);

        Assert.Equal(_assetAccountId, debit.AccountId);
        Assert.Equal(25m, debit.DebitAmount);
        Assert.Equal(_grniAccountId, credit.AccountId);
        Assert.Equal(25m, credit.CreditAmount);
    }

    [Fact]
    public async Task Issue_DebitsConsumptionAndCreditsInventory()
    {
        MapAccounts();

        await CreateHandler().Handle(CostEvent(InventoryCostDirection.Issued, 4m, 3m), CancellationToken.None);

        var entry = Assert.Single(_sender.JournalEntries);

        Assert.Equal(_expenseAccountId, Assert.Single(entry.Lines, l => l.DebitAmount > 0).AccountId);
        Assert.Equal(_assetAccountId, Assert.Single(entry.Lines, l => l.CreditAmount > 0).AccountId);
    }

    /// <summary>
    /// The plan's named requirement. The outbox is at-least-once, so the same envelope arriving twice
    /// must not double the books.
    /// </summary>
    [Fact]
    public async Task RedeliveredMessage_DoesNotPostASecondEntry()
    {
        MapAccounts();

        var eventId = Guid.NewGuid();
        var handler = CreateHandler();

        await handler.Handle(CostEvent(InventoryCostDirection.Received, 10m, 2.50m, eventId), CancellationToken.None);
        await handler.Handle(CostEvent(InventoryCostDirection.Received, 10m, 2.50m, eventId), CancellationToken.None);

        Assert.Single(_sender.JournalEntries);
    }

    /// <summary>
    /// An internal transfer moves value that is already in stock between locations. Posting its
    /// inbound leg as a purchase would inflate both the stock account and payables.
    /// </summary>
    [Fact]
    public async Task TransferInLeg_PostsNothing()
    {
        MapAccounts();

        await CreateHandler().Handle(CostEvent(InventoryCostDirection.Absorbed, 5m, 2m), CancellationToken.None);

        Assert.Empty(_sender.JournalEntries);
    }

    /// <summary>
    /// Bookkeeping being unconfigured must not be able to break stock movement. Nothing posts, and
    /// nothing throws.
    /// </summary>
    [Fact]
    public async Task WithNoAccountMapping_PostsNothingAndDoesNotThrow()
    {
        await CreateHandler().Handle(CostEvent(InventoryCostDirection.Received, 10m, 2.50m), CancellationToken.None);

        Assert.Empty(_sender.JournalEntries);
    }

    [Fact]
    public async Task UnrelatedEventType_IsIgnored()
    {
        MapAccounts();

        var unrelated = new IntegrationEventNotification(new IntegrationEvent(
            Guid.NewGuid(), InventoryEventTypes.StockDisposed, 1, DateTimeOffset.UtcNow,
            "DisposalRequest", Guid.NewGuid(), Guid.NewGuid(), new Dictionary<string, string>()));

        await CreateHandler().Handle(unrelated, CancellationToken.None);

        Assert.Empty(_sender.JournalEntries);
    }

    /// <summary>
    /// A movement outside any open period is held back rather than forced into a closed one. It stays
    /// unmarked so a later sweep can pick it up once finance opens the period.
    /// </summary>
    [Fact]
    public async Task MovementOutsideAnyOpenPeriod_PostsNothing()
    {
        MapAccounts();

        var outOfPeriod = new IntegrationEventNotification(new IntegrationEvent(
            Guid.NewGuid(), InventoryEventTypes.InventoryCostPosted, 1,
            new DateTimeOffset(2025, 3, 1, 0, 0, 0, TimeSpan.Zero),
            "Item", _itemId, Guid.NewGuid(),
            new Dictionary<string, string>
            {
                ["warehouseId"] = _warehouseId.ToString(),
                ["quantity"] = "1",
                ["unitCost"] = "1",
                ["currencyCode"] = "JOD",
                ["direction"] = nameof(InventoryCostDirection.Received),
            }));

        await CreateHandler().Handle(outOfPeriod, CancellationToken.None);

        Assert.Empty(_sender.JournalEntries);
    }

    public void Dispose() => _fixture.Dispose();
}
