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
    private readonly Guid _writeOffAccountId;
    private readonly Guid _varianceAccountId;
    private readonly Guid _itemId = Guid.NewGuid();
    private readonly Guid _warehouseId = Guid.NewGuid();

    public InventoryCostToJournalHandlerTests()
    {
        var asset = Account.Create("1300", "Inventory", AccountType.Asset, isPostingAccount: true);
        var grni = Account.Create("2110", "Goods received not invoiced", AccountType.Liability, isPostingAccount: true);
        var expense = Account.Create("5100", "Medical supplies consumed", AccountType.Expense, isPostingAccount: true);

        var writeOff = Account.Create("5200", "Stock write-offs", AccountType.Expense, isPostingAccount: true);
        var variance = Account.Create("5300", "Stock count variance", AccountType.Expense, isPostingAccount: true);

        _fixture.DbContext.Accounts.AddRange(asset, grni, expense, writeOff, variance);

        _writeOffAccountId = writeOff.Id;
        _varianceAccountId = variance.Id;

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
            InventoryPostingAccountMap.Create(InventoryPostingPurpose.ConsumptionExpense, _expenseAccountId),
            InventoryPostingAccountMap.Create(InventoryPostingPurpose.WriteOffExpense, _writeOffAccountId),
            InventoryPostingAccountMap.Create(InventoryPostingPurpose.AdjustmentVariance, _varianceAccountId));

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private InventoryCostToJournalHandler CreateHandler() =>
        new(_fixture.DbContext, _sender, new GreenLand.Persistence.Integration.InboxGuard(_fixture.DbContext, new FakeDateTimeProvider()),
            NullLogger<InventoryCostToJournalHandler>.Instance);

    private IntegrationEventNotification CostEvent(
        InventoryCostDirection direction, decimal quantity, decimal unitCost, Guid? eventId = null,
        string? currencyCode = "JOD", InventoryTransactionType? transactionType = null, string? reasonCode = null)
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

        if (transactionType is not null)
            payload["transactionType"] = transactionType.Value.ToString();

        if (reasonCode is not null)
            payload["reasonCode"] = reasonCode;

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

    private (Guid Debit, Guid Credit) PostedAccounts()
    {
        var entry = Assert.Single(_sender.JournalEntries);

        return (Assert.Single(entry.Lines, l => l.DebitAmount > 0).AccountId,
            Assert.Single(entry.Lines, l => l.CreditAmount > 0).AccountId);
    }

    /// <summary>Stock is on the books of the company that owns its warehouse (spec §47).</summary>
    [Fact]
    public async Task AMovementInACompanysWarehouse_IsPostedToThatCompany()
    {
        MapAccounts();
        var company = Company.Create("LAB", "GreenLand Labs");
        var warehouse = Warehouse.Create("WH-LAB", "Lab store");
        _fixture.DbContext.Companies.Add(company);
        _fixture.DbContext.Warehouses.Add(warehouse);
        _fixture.DbContext.WarehouseCompanies.Add(WarehouseCompany.Create(warehouse.Id, company.Id));
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var movement = CostEvent(InventoryCostDirection.Issued, 2m, 5m, transactionType: InventoryTransactionType.Issue);
        ((IDictionary<string, string>)movement.Event.Payload)["warehouseId"] = warehouse.Id.ToString();

        await CreateHandler().Handle(movement, CancellationToken.None);

        var entry = Assert.Single(_sender.JournalEntries);
        Assert.All(entry.Lines, l => Assert.Equal(company.Id, l.CompanyId));
    }

    /// <summary>A sale's shipment is cost of goods sold, not consumption -- when a COGS account is mapped.</summary>
    [Fact]
    public async Task SalesDelivery_IsCostOfGoodsSold_WhenMapped()
    {
        MapAccounts();
        var cogs = Account.Create("5000", "Cost of goods sold", AccountType.Expense, isPostingAccount: true);
        _fixture.DbContext.Accounts.Add(cogs);
        _fixture.DbContext.InventoryPostingAccountMaps.Add(InventoryPostingAccountMap.Create(InventoryPostingPurpose.CostOfGoodsSold, cogs.Id));
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        await CreateHandler().Handle(
            CostEvent(InventoryCostDirection.Issued, 4m, 8m, transactionType: InventoryTransactionType.Issue, reasonCode: InventoryReasonCodes.SalesDelivery),
            CancellationToken.None);

        var (debit, credit) = PostedAccounts();
        Assert.Equal(cogs.Id, debit);
        Assert.Equal(_assetAccountId, credit);
    }

    [Fact]
    public async Task SalesDelivery_WithNoCostOfGoodsSoldMapped_FallsBackToConsumption()
    {
        MapAccounts();

        await CreateHandler().Handle(
            CostEvent(InventoryCostDirection.Issued, 4m, 8m, transactionType: InventoryTransactionType.Issue, reasonCode: InventoryReasonCodes.SalesDelivery),
            CancellationToken.None);

        var (debit, credit) = PostedAccounts();
        Assert.Equal(_expenseAccountId, debit);
        Assert.Equal(_assetAccountId, credit);
    }

    /// <summary>Goods coming back from a customer undo the cost of the sale, not a purchase: no GRNI accrual.</summary>
    [Theory]
    [InlineData(InventoryReasonCodes.SalesReturn)]
    [InlineData(InventoryReasonCodes.SalesDeliveryVoid)]
    public async Task GoodsBackFromACustomer_ReverseTheCostOfTheSale(string reasonCode)
    {
        MapAccounts();

        await CreateHandler().Handle(
            CostEvent(InventoryCostDirection.Absorbed, 4m, 8m, transactionType: InventoryTransactionType.ReturnIn, reasonCode: reasonCode),
            CancellationToken.None);

        var (debit, credit) = PostedAccounts();
        Assert.Equal(_assetAccountId, debit);
        Assert.Equal(_expenseAccountId, credit);
    }

    /// <summary>
    /// Voiding a receipt is an outbound movement, but it is not consumption: it takes back stock the
    /// receipt accrued a liability for. Booking it as consumption expense (what direction alone
    /// implies) leaves the accrual standing forever and overstates expense.
    /// </summary>
    [Theory]
    [InlineData(InventoryReasonCodes.GoodsReceiptVoid)]
    [InlineData(InventoryReasonCodes.SupplierReturn)]
    public async Task StockGoingBackToTheSupplier_ReversesGoodsReceivedNotInvoiced(string reasonCode)
    {
        MapAccounts();

        await CreateHandler().Handle(
            CostEvent(InventoryCostDirection.Issued, 10m, 7m, transactionType: InventoryTransactionType.Issue, reasonCode: reasonCode),
            CancellationToken.None);

        var (debit, credit) = PostedAccounts();
        Assert.Equal(_grniAccountId, debit);
        Assert.Equal(_assetAccountId, credit);
    }

    /// <summary>
    /// The description is what an auditor reads in the ledger. "Issued" would describe a receipt
    /// void or a write-off exactly as well as consumption, so each kind says what it was.
    /// </summary>
    [Theory]
    [InlineData(InventoryCostDirection.Received, InventoryTransactionType.Receipt, null, "Inventory received:")]
    [InlineData(InventoryCostDirection.Issued, InventoryTransactionType.Issue, null, "Inventory issued:")]
    [InlineData(InventoryCostDirection.Issued, InventoryTransactionType.Issue, InventoryReasonCodes.GoodsReceiptVoid, "Inventory receipt reversed:")]
    [InlineData(InventoryCostDirection.Issued, InventoryTransactionType.Issue, InventoryReasonCodes.SupplierReturn, "Inventory returned to supplier:")]
    [InlineData(InventoryCostDirection.Issued, InventoryTransactionType.DisposalOut, null, "Inventory written off:")]
    [InlineData(InventoryCostDirection.Issued, InventoryTransactionType.NegativeAdjustment, null, "Inventory count loss:")]
    [InlineData(InventoryCostDirection.Absorbed, InventoryTransactionType.PositiveAdjustment, null, "Inventory count gain:")]
    public async Task EntryDescription_SaysWhatKindOfMovementItWas(
        InventoryCostDirection direction, InventoryTransactionType type, string? reasonCode, string expectedPrefix)
    {
        MapAccounts();

        await CreateHandler().Handle(
            CostEvent(direction, 2m, 3m, transactionType: type, reasonCode: reasonCode), CancellationToken.None);

        var entry = Assert.Single(_sender.JournalEntries);
        Assert.StartsWith(expectedPrefix, entry.Description);
    }

    [Fact]
    public async Task Disposal_IsBookedAsAWriteOff()
    {
        MapAccounts();

        await CreateHandler().Handle(
            CostEvent(InventoryCostDirection.Issued, 3m, 2m, transactionType: InventoryTransactionType.DisposalOut),
            CancellationToken.None);

        var (debit, credit) = PostedAccounts();
        Assert.Equal(_writeOffAccountId, debit);
        Assert.Equal(_assetAccountId, credit);
    }

    [Fact]
    public async Task CountLoss_IsBookedAsAVariance()
    {
        MapAccounts();

        await CreateHandler().Handle(
            CostEvent(InventoryCostDirection.Issued, 3m, 2m, transactionType: InventoryTransactionType.NegativeAdjustment),
            CancellationToken.None);

        var (debit, credit) = PostedAccounts();
        Assert.Equal(_varianceAccountId, debit);
        Assert.Equal(_assetAccountId, credit);
    }

    [Fact]
    public async Task CountGain_CreditsTheVarianceAccountAndRaisesInventory()
    {
        MapAccounts();

        await CreateHandler().Handle(
            CostEvent(InventoryCostDirection.Absorbed, 3m, 2m, transactionType: InventoryTransactionType.PositiveAdjustment),
            CancellationToken.None);

        var (debit, credit) = PostedAccounts();
        Assert.Equal(_assetAccountId, debit);
        Assert.Equal(_varianceAccountId, credit);
    }

    /// <summary>
    /// The outbound leg of an internal transfer moves value between warehouses; its receiving leg
    /// posts nothing, so posting this one as consumption would book an expense for stock that is
    /// still owned.
    /// </summary>
    [Theory]
    [InlineData(InventoryTransactionType.TransferOut)]
    [InlineData(InventoryTransactionType.TransferInTransitOut)]
    public async Task InternalTransferOutboundLeg_PostsNothing(InventoryTransactionType type)
    {
        MapAccounts();

        await CreateHandler().Handle(
            CostEvent(InventoryCostDirection.Issued, 5m, 2m, transactionType: type), CancellationToken.None);

        Assert.Empty(_sender.JournalEntries);
    }

    /// <summary>With no Cost of Goods Sold mapping a sales delivery costs to Consumption Expense, as it always did.</summary>
    [Fact]
    public async Task SalesDelivery_WithoutACogsMapping_CostsToConsumption()
    {
        MapAccounts();

        await CreateHandler().Handle(
            CostEvent(InventoryCostDirection.Issued, 4m, 3m, transactionType: InventoryTransactionType.Issue, reasonCode: InventoryReasonCodes.SalesDelivery),
            CancellationToken.None);

        var (debit, credit) = PostedAccounts();
        Assert.Equal(_expenseAccountId, debit);
        Assert.Equal(_assetAccountId, credit);
    }

    [Fact]
    public async Task SalesDelivery_WithACogsMapping_DebitsCostOfGoodsSold_AndAReturnCreditsItBack()
    {
        MapAccounts();
        var cogs = Account.Create("5000", "Cost of goods sold", AccountType.Expense, isPostingAccount: true);
        _fixture.DbContext.Accounts.Add(cogs);
        _fixture.DbContext.InventoryPostingAccountMaps.Add(InventoryPostingAccountMap.Create(InventoryPostingPurpose.CostOfGoodsSold, cogs.Id));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        await CreateHandler().Handle(
            CostEvent(InventoryCostDirection.Issued, 4m, 3m, transactionType: InventoryTransactionType.Issue, reasonCode: InventoryReasonCodes.SalesDelivery),
            CancellationToken.None);
        await CreateHandler().Handle(
            CostEvent(InventoryCostDirection.Absorbed, 1m, 3m, transactionType: InventoryTransactionType.ReturnIn, reasonCode: InventoryReasonCodes.SalesReturn),
            CancellationToken.None);

        Assert.Equal(2, _sender.JournalEntries.Count);
        var delivery = _sender.JournalEntries[0];
        Assert.Equal(cogs.Id, Assert.Single(delivery.Lines, l => l.DebitAmount > 0).AccountId);
        Assert.Equal(_assetAccountId, Assert.Single(delivery.Lines, l => l.CreditAmount > 0).AccountId);

        var salesReturn = _sender.JournalEntries[1];
        Assert.Equal(_assetAccountId, Assert.Single(salesReturn.Lines, l => l.DebitAmount > 0).AccountId);
        Assert.Equal(cogs.Id, Assert.Single(salesReturn.Lines, l => l.CreditAmount > 0).AccountId);
        Assert.Equal(3m, salesReturn.Lines.Sum(l => l.DebitAmount));
    }

    [Fact]
    public async Task OrdinaryIssue_StillCountsAsConsumption()
    {
        MapAccounts();

        await CreateHandler().Handle(
            CostEvent(InventoryCostDirection.Issued, 4m, 3m, transactionType: InventoryTransactionType.Issue),
            CancellationToken.None);

        var (debit, credit) = PostedAccounts();
        Assert.Equal(_expenseAccountId, debit);
        Assert.Equal(_assetAccountId, credit);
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

        // Traceable to the movement that produced it (spec §87).
        Assert.Equal(InventoryPostingSource.SourceType, entry.SourceType);
        Assert.NotEqual(Guid.Empty, entry.SourceId);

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
