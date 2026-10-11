using GreenLand.Application.Features.Billing.LandedCosts;
using GreenLand.Application.Features.Billing.PurchaseInvoices.Commands.CancelPurchaseInvoice;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Inventory.GoodsReceipts.Commands.CreateGoodsReceipt;
using GreenLand.Application.Features.Inventory.GoodsReceipts.Commands.VoidGoodsReceipt;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using BillingSupplier = GreenLand.Domain.Entities.Billing.Supplier;
using InventorySupplier = GreenLand.Domain.Entities.Inventory.Supplier;

namespace GreenLand.Application.Tests.Features.Billing.LandedCosts;

/// <summary>Spec §131-132 through the application layer: a real goods receipt, landed cost drafted and
/// posted against it, and what that does to the receipt line, the cost layer, the running average and
/// the ledger.</summary>
public class LandedCostHandlerTests : IDisposable
{
    private static readonly DateOnly AllocationDate = new(2026, 1, 15);

    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeDateTimeProvider _dateTimeProvider = new();
    private readonly Guid _itemA;
    private readonly Guid _itemB;
    private readonly Guid _warehouseId;
    private readonly Guid _purchaseOrderId;
    private readonly Guid _orderLineA;
    private readonly Guid _orderLineB;
    private readonly Guid _forwarderId;
    private readonly Guid _inventoryAccountId;
    private readonly Guid _grniAccountId;
    private readonly Guid _consumptionAccountId;
    private readonly Guid _accrualAccountId;
    private readonly Guid _expenseAccountId;
    private readonly Guid _vatId;

    public LandedCostHandlerTests()
    {
        var category = ItemCategory.Create("CAT1", "Category 1");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var warehouse = Warehouse.Create("WH1", "Warehouse One");
        var goodsSupplier = InventorySupplier.Create("SUP1", "Supplier One");

        _fixture.DbContext.ItemCategories.Add(category);
        _fixture.DbContext.UnitsOfMeasure.Add(uom);
        _fixture.DbContext.Warehouses.Add(warehouse);
        _fixture.DbContext.Suppliers.Add(goodsSupplier);
        _fixture.DbContext.SaveChanges();

        var itemA = Item.Create("ITEM-A", "Item A", category.Id, uom.Id);
        var itemB = Item.Create("ITEM-B", "Item B", category.Id, uom.Id);
        _fixture.DbContext.Items.AddRange(itemA, itemB);
        _fixture.DbContext.SaveChanges();

        var po = PurchaseOrder.Create("PO-1", goodsSupplier.Id, warehouse.Id);
        po.AddLine(itemA.Id, 10m);
        po.AddLine(itemB.Id, 30m);
        po.Submit();
        po.Approve(Guid.NewGuid(), DateTimeOffset.UtcNow);
        _fixture.DbContext.PurchaseOrders.Add(po);

        var currency = Currency.Create("JOD", "Jordanian Dinar", "JD", 3, isBaseCurrency: true);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var period = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var inventory = Account.Create("1400", "Inventory", AccountType.Asset, isPostingAccount: true);
        var grni = Account.Create("2150", "Goods Received Not Invoiced", AccountType.Liability, isPostingAccount: true);
        var consumption = Account.Create("5100", "Consumption", AccountType.Expense, isPostingAccount: true);
        var accrual = Account.Create("2160", "Landed Cost Accrual", AccountType.Liability, isPostingAccount: true);
        var expense = Account.Create("5200", "Import Service Fees", AccountType.Expense, isPostingAccount: true);
        var forwarder = BillingSupplier.Create("FWD1", "Freight Forwarder", null, 30);
        var vat = TaxCode.Create("VAT16", "Standard VAT", 16m, new DateOnly(2026, 1, 1), null);

        _fixture.DbContext.Currencies.Add(currency);
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(period);
        _fixture.DbContext.Accounts.AddRange(inventory, grni, consumption, accrual, expense);
        _fixture.DbContext.BillingSuppliers.Add(forwarder);
        _fixture.DbContext.TaxCodes.Add(vat);
        _fixture.DbContext.InventoryPostingAccountMaps.AddRange(
            InventoryPostingAccountMap.Create(InventoryPostingPurpose.InventoryAsset, inventory.Id),
            InventoryPostingAccountMap.Create(InventoryPostingPurpose.GoodsReceivedNotInvoiced, grni.Id),
            InventoryPostingAccountMap.Create(InventoryPostingPurpose.ConsumptionExpense, consumption.Id));
        _fixture.DbContext.SaveChanges();

        _itemA = itemA.Id;
        _itemB = itemB.Id;
        _warehouseId = warehouse.Id;
        _purchaseOrderId = po.Id;
        _orderLineA = po.Lines.Single(l => l.ItemId == itemA.Id).Id;
        _orderLineB = po.Lines.Single(l => l.ItemId == itemB.Id).Id;
        _forwarderId = forwarder.Id;
        _inventoryAccountId = inventory.Id;
        _grniAccountId = grni.Id;
        _consumptionAccountId = consumption.Id;
        _accrualAccountId = accrual.Id;
        _expenseAccountId = expense.Id;
        _vatId = vat.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    public void Dispose() => _fixture.Dispose();

    private void ConfigurePostingRule()
    {
        _fixture.DbContext.PostingRules.Add(
            PostingRule.Create(PostingRuleEvents.LandedCostPosted, _expenseAccountId, _accrualAccountId, null));
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private async Task<(Guid LineA, Guid LineB)> ReceiveAsync(decimal? unitCostA = 5m, decimal? unitCostB = 5m)
    {
        var handler = new CreateGoodsReceiptCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, _dateTimeProvider, _fixture.ConcurrencyLock,
            _fixture.DocumentNumberGenerator, new FakeCurrentUserService());

        var result = await handler.Handle(
            new CreateGoodsReceiptCommand(
                _purchaseOrderId, "DN-001",
                [
                    new CreateGoodsReceiptLineInput(_orderLineA, 10m, UnitCost: unitCostA),
                    new CreateGoodsReceiptLineInput(_orderLineB, 30m, UnitCost: unitCostB),
                ]),
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var lines = await _fixture.DbContext.GoodsReceiptLines.Where(l => l.GoodsReceiptId == result.Value).ToListAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        return (lines.Single(l => l.ItemId == _itemA).Id, lines.Single(l => l.ItemId == _itemB).Id);
    }

    /// <summary>Freight by weight from the goods supplier, duty by value from a customs broker, and a
    /// broker's service fee that is an expense rather than part of what the goods cost.</summary>
    private LandedCostChargeInput[] ShipmentCharges() =>
    [
        new(LandedCostChargeType.Shipping, LandedCostTreatment.InventoryCost, LandedCostAllocationBasis.Weight,
            LandedCostPayee.GoodsSupplier, 40m, Reference: "BL-778"),
        new(LandedCostChargeType.Customs, LandedCostTreatment.InventoryCost, LandedCostAllocationBasis.Value,
            LandedCostPayee.ThirdParty, 100m, SupplierId: _forwarderId),
        new(LandedCostChargeType.ServiceFee, LandedCostTreatment.Expense, LandedCostAllocationBasis.Quantity,
            LandedCostPayee.ThirdParty, 15m, SupplierId: _forwarderId, TaxCodeId: _vatId, IsTaxRecoverable: true),
    ];

    private static LandedCostReceiptLineInput[] Lines(Guid lineA, Guid lineB) =>
        [new(lineA, WeightKg: 30m), new(lineB, WeightKg: 10m)];

    private async Task<Guid> CreateDraftAsync(LandedCostReceiptLineInput[] lines, LandedCostChargeInput[] charges)
    {
        var handler = new CreateLandedCostAllocationCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _fixture.DocumentNumberGenerator);

        var result = await handler.Handle(
            new CreateLandedCostAllocationCommand(AllocationDate, "Shipment 42", lines, charges), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();
        return result.Value;
    }

    private PostLandedCostAllocationCommandHandler PostHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _fixture.ConcurrencyLock, _dateTimeProvider);

    private ReverseLandedCostAllocationCommandHandler ReverseHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _fixture.ConcurrencyLock, _dateTimeProvider);

    private async Task<Guid> PostedShipmentAsync()
    {
        ConfigurePostingRule();
        var (lineA, lineB) = await ReceiveAsync();
        var id = await CreateDraftAsync(Lines(lineA, lineB), ShipmentCharges());
        var posted = await PostHandler().Handle(new PostLandedCostAllocationCommand(id), CancellationToken.None);
        Assert.True(posted.IsSuccess, posted.IsFailure ? posted.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();
        return id;
    }

    [Fact]
    public async Task Reverse_TakesTheLandedCostBackOutOfEveryBatch_AndReleasesTheAccruals()
    {
        var id = await PostedShipmentAsync();

        var result = await ReverseHandler().Handle(new ReverseLandedCostAllocationCommand(id, AllocationDate), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.All(await _fixture.DbContext.GoodsReceiptLines.ToListAsync(), l => Assert.Equal(0m, l.LandedCostPerUnit));
        Assert.All(await _fixture.DbContext.InventoryCostLayers.ToListAsync(), l => Assert.Equal(5m, l.UnitCost));
        var stateA = await _fixture.DbContext.ItemCostStates.SingleAsync(s => s.ItemId == _itemA);
        var stateB = await _fixture.DbContext.ItemCostStates.SingleAsync(s => s.ItemId == _itemB);
        Assert.Equal(50m, stateA.TotalValue);
        Assert.Equal(150m, stateB.TotalValue);

        var allocation = await _fixture.DbContext.LandedCostAllocations.SingleAsync(a => a.Id == id);
        Assert.Equal(LandedCostAllocationStatus.Reversed, allocation.Status);

        var entry = await _fixture.DbContext.JournalEntries.Include(e => e.Lines).SingleAsync(e => e.Id == allocation.ReversalJournalEntryId);
        decimal Debit(Guid account) => entry.Lines.Where(l => l.AccountId == account).Sum(l => l.DebitAmount);
        decimal Credit(Guid account) => entry.Lines.Where(l => l.AccountId == account).Sum(l => l.CreditAmount);
        Assert.Equal(40m, Debit(_grniAccountId));
        Assert.Equal(115m, Debit(_accrualAccountId));
        Assert.Equal(140m, Credit(_inventoryAccountId));
        Assert.Equal(15m, Credit(_expenseAccountId));
    }

    [Fact]
    public async Task Reverse_AfterSomeOfTheBatchWasIssued_CreditsTheIssuedShareToConsumption()
    {
        var (lineA, _) = await ReceiveAsync();
        LandedCostChargeInput[] freight =
        [
            new(LandedCostChargeType.Shipping, LandedCostTreatment.InventoryCost, LandedCostAllocationBasis.Quantity, LandedCostPayee.GoodsSupplier, 20m),
        ];
        var id = await CreateDraftAsync([new(lineA)], freight);
        Assert.True((await PostHandler().Handle(new PostLandedCostAllocationCommand(id), CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        // 6 of the 10 leave at the landed 7 a unit; 4 stay.
        var issue = InventoryTransaction.Create(InventoryTransactionType.Issue, _itemA, _warehouseId, 6m, stockStatus: StockStatus.PendingInspection);
        _fixture.DbContext.InventoryTransactions.Add(issue);
        await StockBalanceProjector.ApplyAsync(_fixture.DbContext, issue, CancellationToken.None);
        await InventoryCostProjector.ApplyAsync(_fixture.DbContext, issue, CancellationToken.None);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await ReverseHandler().Handle(new ReverseLandedCostAllocationCommand(id, AllocationDate), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var state = await _fixture.DbContext.ItemCostStates.SingleAsync(s => s.ItemId == _itemA);
        Assert.Equal(20m, state.TotalValue); // the 4 left, back at the supplier's 5

        var allocation = await _fixture.DbContext.LandedCostAllocations.SingleAsync(a => a.Id == id);
        var entry = await _fixture.DbContext.JournalEntries.Include(e => e.Lines).SingleAsync(e => e.Id == allocation.ReversalJournalEntryId);
        Assert.Equal(8m, entry.Lines.Where(l => l.AccountId == _inventoryAccountId).Sum(l => l.CreditAmount));
        Assert.Equal(12m, entry.Lines.Where(l => l.AccountId == _consumptionAccountId).Sum(l => l.CreditAmount));
        Assert.Equal(20m, entry.Lines.Where(l => l.AccountId == _grniAccountId).Sum(l => l.DebitAmount));
    }

    [Fact]
    public async Task ThirdPartyInvoice_IsFoundAndLinkedToTheAccrual_AndHoldsOffReversalUntilCancelled()
    {
        var id = await PostedShipmentAsync();
        var periodId = (await _fixture.DbContext.FiscalPeriods.AsNoTracking().FirstAsync()).Id;

        // The broker bills duty 100 and the fee 15: 115 before tax, the two charges it owes.
        var invoice = TestDoubles.TestInvoices.Purchase(_ => "PINV-FWD", _forwarderId, periodId, AllocationDate, _grniAccountId, _expenseAccountId, 115m);
        _fixture.DbContext.PurchaseInvoices.Add(invoice);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var linked = await new LinkPurchaseInvoiceToLandedCostCommandHandler(_fixture.DbContext, _fixture.UnitOfWork)
            .Handle(new LinkPurchaseInvoiceToLandedCostCommand(invoice.Id), CancellationToken.None);

        Assert.True(linked.IsSuccess, linked.IsFailure ? linked.FirstError.Message : null);
        Assert.Equal(id, linked.Value);
        _fixture.DbContext.ChangeTracker.Clear();

        var stored = await _fixture.DbContext.PurchaseInvoices.Include(i => i.Lines).SingleAsync(i => i.Id == invoice.Id);
        Assert.Equal(id, stored.LandedCostAllocationId);
        Assert.All(stored.Lines, l => Assert.Equal(_accrualAccountId, l.ExpenseAccountId));
        var charges = await _fixture.DbContext.LandedCostAllocations.Include(a => a.Charges).SelectMany(a => a.Charges).ToListAsync();
        Assert.Equal(2, charges.Count(c => c.PurchaseInvoiceId == invoice.Id));
        _fixture.DbContext.ChangeTracker.Clear();

        var refused = await ReverseHandler().Handle(new ReverseLandedCostAllocationCommand(id, AllocationDate), CancellationToken.None);
        Assert.Equal("LandedCost.InvoiceLinked", refused.FirstError.Code);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.True((await new CancelPurchaseInvoiceCommandHandler(_fixture.UnitOfWork, _fixture.DbContext)
            .Handle(new CancelPurchaseInvoiceCommand(invoice.Id), CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var reversed = await ReverseHandler().Handle(new ReverseLandedCostAllocationCommand(id, AllocationDate), CancellationToken.None);
        Assert.True(reversed.IsSuccess, reversed.IsFailure ? reversed.FirstError.Message : null);
    }

    [Fact]
    public async Task ThirdPartyInvoice_ThatMatchesNoLandedCost_IsNotLinked()
    {
        await PostedShipmentAsync();
        var periodId = (await _fixture.DbContext.FiscalPeriods.AsNoTracking().FirstAsync()).Id;
        var invoice = TestDoubles.TestInvoices.Purchase(_ => "PINV-FWD", _forwarderId, periodId, AllocationDate, _grniAccountId, _expenseAccountId, 90m);
        _fixture.DbContext.PurchaseInvoices.Add(invoice);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var linked = await new LinkPurchaseInvoiceToLandedCostCommandHandler(_fixture.DbContext, _fixture.UnitOfWork)
            .Handle(new LinkPurchaseInvoiceToLandedCostCommand(invoice.Id), CancellationToken.None);

        Assert.Equal("PurchaseInvoice.LandedCostNotFound", linked.FirstError.Code);
    }

    [Fact]
    public async Task Preview_ShowsEachLinesShareAndLandedUnitCost_WithoutSavingAnything()
    {
        var (lineA, lineB) = await ReceiveAsync();

        var preview = await new PreviewLandedCostAllocationQueryHandler(_fixture.DbContext).Handle(
            new PreviewLandedCostAllocationQuery(AllocationDate, null, Lines(lineA, lineB), ShipmentCharges()), CancellationToken.None);

        Assert.True(preview.IsSuccess, preview.IsFailure ? preview.FirstError.Message : null);
        var a = preview.Value.Lines.Single(l => l.GoodsReceiptLineId == lineA);
        var b = preview.Value.Lines.Single(l => l.GoodsReceiptLineId == lineB);

        // A: 30 of 40 freight by weight + 25 of 100 duty by value (50 of 200).
        Assert.Equal(55m, a.AllocatedAmount);
        Assert.Equal(5.5m, a.AllocatedPerUnit);
        Assert.Equal(10.5m, a.LandedUnitCost);
        Assert.Equal(85m, b.AllocatedAmount);
        Assert.Equal(140m, preview.Value.InventoryCostTotal);
        Assert.Equal(15m, preview.Value.ExpenseTotal);
        Assert.Equal(2.4m, preview.Value.TaxTotal);
        Assert.Null(a.CapitalizedAmount);

        Assert.Empty(await _fixture.DbContext.LandedCostAllocations.ToListAsync());
    }

    [Fact]
    public async Task Post_RaisesReceiptLineLayerAndAverage_AndJournalsEachChargeToItsAccrual()
    {
        ConfigurePostingRule();
        var (lineA, lineB) = await ReceiveAsync();
        var id = await CreateDraftAsync(Lines(lineA, lineB), ShipmentCharges());

        var result = await PostHandler().Handle(new PostLandedCostAllocationCommand(id), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var receiptA = await _fixture.DbContext.GoodsReceiptLines.SingleAsync(l => l.Id == lineA);
        var receiptB = await _fixture.DbContext.GoodsReceiptLines.SingleAsync(l => l.Id == lineB);
        Assert.Equal(5m, receiptA.UnitCost);
        Assert.Equal(5.5m, receiptA.LandedCostPerUnit);
        Assert.Equal(10.5m, receiptA.LandedUnitCost);
        Assert.Equal(Math.Round(85m / 30m, 6), receiptB.LandedCostPerUnit);

        var layerA = await _fixture.DbContext.InventoryCostLayers.SingleAsync(l => l.GoodsReceiptLineId == lineA);
        Assert.Equal(10.5m, layerA.UnitCost);

        var stateA = await _fixture.DbContext.ItemCostStates.SingleAsync(s => s.ItemId == _itemA && s.WarehouseId == _warehouseId);
        var stateB = await _fixture.DbContext.ItemCostStates.SingleAsync(s => s.ItemId == _itemB && s.WarehouseId == _warehouseId);
        Assert.Equal(105m, stateA.TotalValue);
        Assert.Equal(10.5m, stateA.AverageUnitCost);
        Assert.Equal(235m, stateB.TotalValue);

        var allocation = await _fixture.DbContext.LandedCostAllocations.Include(a => a.ReceiptLines).SingleAsync(a => a.Id == id);
        Assert.Equal(LandedCostAllocationStatus.Posted, allocation.Status);
        Assert.All(allocation.ReceiptLines, l => Assert.Equal(l.AllocatedAmount, l.CapitalizedAmount));

        var entry = await _fixture.DbContext.JournalEntries.Include(e => e.Lines).SingleAsync(e => e.Id == allocation.JournalEntryId);
        Assert.Equal(JournalEntryStatus.Posted, entry.Status);
        Assert.Equal(entry.Lines.Sum(l => l.DebitAmount), entry.Lines.Sum(l => l.CreditAmount));

        decimal Debit(Guid account) => entry.Lines.Where(l => l.AccountId == account).Sum(l => l.DebitAmount);
        decimal Credit(Guid account) => entry.Lines.Where(l => l.AccountId == account).Sum(l => l.CreditAmount);

        Assert.Equal(140m, Debit(_inventoryAccountId));
        Assert.Equal(15m, Debit(_expenseAccountId));
        Assert.Equal(40m, Credit(_grniAccountId));
        // Recoverable VAT on the fee is reclaimed through the broker's own invoice, so only its net is accrued.
        Assert.Equal(115m, Credit(_accrualAccountId));
    }

    [Fact]
    public async Task Post_AfterSomeOfTheBatchWasIssued_ChargesTheIssuedShareToConsumption()
    {
        var (lineA, lineB) = await ReceiveAsync();

        var issue = InventoryTransaction.Create(
            InventoryTransactionType.Issue, _itemA, _warehouseId, 6m, stockStatus: StockStatus.PendingInspection);
        _fixture.DbContext.InventoryTransactions.Add(issue);
        await StockBalanceProjector.ApplyAsync(_fixture.DbContext, issue, CancellationToken.None);
        await InventoryCostProjector.ApplyAsync(_fixture.DbContext, issue, CancellationToken.None);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        LandedCostChargeInput[] freight =
        [
            new(LandedCostChargeType.Shipping, LandedCostTreatment.InventoryCost, LandedCostAllocationBasis.Quantity,
                LandedCostPayee.GoodsSupplier, 20m),
        ];
        var id = await CreateDraftAsync([new(lineA)], freight);

        var result = await PostHandler().Handle(new PostLandedCostAllocationCommand(id), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        // 4 of the 10 units are left, so 8 of the 20 stays in stock and 12 is what the issued 6 should have cost.
        var line = await _fixture.DbContext.LandedCostReceiptLines.SingleAsync(l => l.LandedCostAllocationId == id);
        Assert.Equal(20m, line.AllocatedAmount);
        Assert.Equal(8m, line.CapitalizedAmount);

        var state = await _fixture.DbContext.ItemCostStates.SingleAsync(s => s.ItemId == _itemA && s.WarehouseId == _warehouseId);
        // 4 left at the supplier's 5, plus the 8 capitalised.
        Assert.Equal(4m, state.QuantityOnHand);
        Assert.Equal(28m, state.TotalValue);
        Assert.Equal(7m, state.AverageUnitCost);

        var allocation = await _fixture.DbContext.LandedCostAllocations.SingleAsync(a => a.Id == id);
        var entry = await _fixture.DbContext.JournalEntries.Include(e => e.Lines).SingleAsync(e => e.Id == allocation.JournalEntryId);
        Assert.Equal(8m, entry.Lines.Where(l => l.AccountId == _inventoryAccountId).Sum(l => l.DebitAmount));
        Assert.Equal(12m, entry.Lines.Where(l => l.AccountId == _consumptionAccountId).Sum(l => l.DebitAmount));
        Assert.Equal(20m, entry.Lines.Where(l => l.AccountId == _grniAccountId).Sum(l => l.CreditAmount));
    }

    [Fact]
    public async Task Post_AThirdPartyChargeWithNoAccrualConfigured_IsRefusedAndChangesNothing()
    {
        var (lineA, lineB) = await ReceiveAsync();
        var id = await CreateDraftAsync(Lines(lineA, lineB), ShipmentCharges());

        var result = await PostHandler().Handle(new PostLandedCostAllocationCommand(id), CancellationToken.None);

        Assert.True(result.IsFailure);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.Equal(0m, (await _fixture.DbContext.GoodsReceiptLines.SingleAsync(l => l.Id == lineA)).LandedCostPerUnit);
        Assert.Equal(LandedCostAllocationStatus.Draft, (await _fixture.DbContext.LandedCostAllocations.SingleAsync(a => a.Id == id)).Status);
        Assert.Empty(await _fixture.DbContext.JournalEntries.ToListAsync());
    }

    [Fact]
    public async Task Create_OverABatchReceivedWithoutAPrice_IsRefused()
    {
        var (lineA, lineB) = await ReceiveAsync(unitCostA: null);

        var result = await new CreateLandedCostAllocationCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _fixture.DocumentNumberGenerator)
            .Handle(new CreateLandedCostAllocationCommand(AllocationDate, null, Lines(lineA, lineB), ShipmentCharges()), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("LandedCost.ReceiptLineNotCosted", result.FirstError.Code);
    }

    [Fact]
    public async Task Create_ByABasisALineDidNotState_IsRefused()
    {
        var (lineA, lineB) = await ReceiveAsync();

        var result = await new CreateLandedCostAllocationCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _fixture.DocumentNumberGenerator)
            .Handle(new CreateLandedCostAllocationCommand(AllocationDate, null, [new(lineA), new(lineB)], ShipmentCharges()), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("LandedCost.CannotAllocate", result.FirstError.Code);
    }

    [Fact]
    public async Task ACancelledDraft_CannotBePosted()
    {
        ConfigurePostingRule();
        var (lineA, lineB) = await ReceiveAsync();
        var id = await CreateDraftAsync(Lines(lineA, lineB), ShipmentCharges());

        var cancelled = await new CancelLandedCostAllocationCommandHandler(_fixture.UnitOfWork, _fixture.DbContext)
            .Handle(new CancelLandedCostAllocationCommand(id), CancellationToken.None);
        Assert.True(cancelled.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await PostHandler().Handle(new PostLandedCostAllocationCommand(id), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("LandedCost.InvalidTransition", result.FirstError.Code);
    }

    [Fact]
    public async Task AReceiptCarryingLandedCost_CanNoLongerBeVoided()
    {
        ConfigurePostingRule();
        var (lineA, lineB) = await ReceiveAsync();
        var id = await CreateDraftAsync(Lines(lineA, lineB), ShipmentCharges());
        Assert.True((await PostHandler().Handle(new PostLandedCostAllocationCommand(id), CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var receiptId = (await _fixture.DbContext.GoodsReceiptLines.SingleAsync(l => l.Id == lineA)).GoodsReceiptId;
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await new VoidGoodsReceiptCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _fixture.ConcurrencyLock)
            .Handle(new VoidGoodsReceiptCommand(receiptId), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("GoodsReceipt.HasLandedCost", result.FirstError.Code);
    }

    [Fact]
    public async Task List_AndGet_ShowTheDraftWithItsReceiptAndCharges()
    {
        var (lineA, lineB) = await ReceiveAsync();
        var id = await CreateDraftAsync(Lines(lineA, lineB), ShipmentCharges());

        var listed = await new ListLandedCostAllocationsQueryHandler(_fixture.DbContext)
            .Handle(new ListLandedCostAllocationsQuery(LandedCostAllocationStatus.Draft), CancellationToken.None);
        var summary = Assert.Single(listed.Value);
        Assert.Equal(3, summary.ChargeCount);
        Assert.Single(summary.GoodsReceiptNumbers);

        var detail = await new GetLandedCostAllocationQueryHandler(_fixture.DbContext)
            .Handle(new GetLandedCostAllocationQuery(id), CancellationToken.None);
        Assert.Equal("Freight Forwarder", detail.Value.Charges.Single(c => c.ChargeType == LandedCostChargeType.Customs).SupplierName);
        Assert.Equal("VAT16", detail.Value.Charges.Single(c => c.ChargeType == LandedCostChargeType.ServiceFee).TaxCode);
    }

    /// <summary>A duty billed in US dollars: the base amount is what the allocation spreads and posts, and the amount,
    /// currency and rate it was billed at are kept alongside it.</summary>
    [Fact]
    public async Task ForeignCurrencyCharge_IsConvertedToBase_AndKeepsWhatWasBilled()
    {
        AddUsDollar();
        var (lineA, lineB) = await ReceiveAsync();

        var id = await CreateDraftAsync(Lines(lineA, lineB), [UsdCustomsDuty(rate: 0.71m)]);

        var charge = (await _fixture.DbContext.LandedCostAllocations.Include(a => a.Charges).SingleAsync(a => a.Id == id)).Charges.Single();
        Assert.Equal(71m, charge.Amount);
        Assert.Equal(100m, charge.DocumentAmount);
        Assert.Equal("USD", charge.CurrencyCode);
        Assert.Equal(0.71m, charge.ExchangeRate);
        Assert.Equal(ExchangeRateSource.Manual, charge.ExchangeRateSource);
    }

    /// <summary>The broker's invoice clears the accrual only when it is in the charge's currency at the charge's rate;
    /// otherwise the accrual would keep a residual nothing books.</summary>
    [Fact]
    public async Task ForeignCurrencyThirdPartyInvoice_LinksOnlyAtTheRateTheChargeWasRecordedAt()
    {
        AddUsDollar();
        ConfigurePostingRule();
        var (lineA, lineB) = await ReceiveAsync();
        var id = await CreateDraftAsync(Lines(lineA, lineB), [UsdCustomsDuty(rate: 0.71m)]);
        Assert.True((await PostHandler().Handle(new PostLandedCostAllocationCommand(id), CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();
        var periodId = (await _fixture.DbContext.FiscalPeriods.AsNoTracking().FirstAsync()).Id;

        var atOtherRate = PurchaseInvoice.Create(
            _ => "PINV-FWD-USD", _forwarderId, periodId, AllocationDate, _grniAccountId, _expenseAccountId,
            currency: new DocumentCurrency("USD", 0.70m, AllocationDate, ExchangeRateSource.Manual));
        atOtherRate.SetLines([new InvoiceLineDraft(null, "Duty", 1m, 100m)]);
        _fixture.DbContext.PurchaseInvoices.Add(atOtherRate);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var refused = await new LinkPurchaseInvoiceToLandedCostCommandHandler(_fixture.DbContext, _fixture.UnitOfWork)
            .Handle(new LinkPurchaseInvoiceToLandedCostCommand(atOtherRate.Id), CancellationToken.None);
        Assert.Equal("PurchaseInvoice.LandedCostNotFound", refused.FirstError.Code);
        _fixture.DbContext.ChangeTracker.Clear();

        var atRecordedRate = PurchaseInvoice.Create(
            _ => "PINV-FWD-USD-2", _forwarderId, periodId, AllocationDate, _grniAccountId, _expenseAccountId,
            currency: new DocumentCurrency("USD", 0.71m, AllocationDate, ExchangeRateSource.Manual));
        atRecordedRate.SetLines([new InvoiceLineDraft(null, "Duty", 1m, 100m)]);
        _fixture.DbContext.PurchaseInvoices.Add(atRecordedRate);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var linked = await new LinkPurchaseInvoiceToLandedCostCommandHandler(_fixture.DbContext, _fixture.UnitOfWork)
            .Handle(new LinkPurchaseInvoiceToLandedCostCommand(atRecordedRate.Id), CancellationToken.None);
        Assert.True(linked.IsSuccess, linked.IsFailure ? linked.FirstError.Message : null);
        Assert.Equal(id, linked.Value);
    }

    private void AddUsDollar()
    {
        _fixture.DbContext.Currencies.Add(Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: false));
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private LandedCostChargeInput UsdCustomsDuty(decimal rate) =>
        new(LandedCostChargeType.Customs, LandedCostTreatment.InventoryCost, LandedCostAllocationBasis.Value,
            LandedCostPayee.ThirdParty, 100m, SupplierId: _forwarderId, CurrencyCode: "USD", ExchangeRate: rate);
}
