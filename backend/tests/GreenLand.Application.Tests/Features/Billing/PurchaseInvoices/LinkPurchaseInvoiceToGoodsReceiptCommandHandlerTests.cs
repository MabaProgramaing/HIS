using GreenLand.Application.Features.Billing.PurchaseInvoices.Commands.CreatePurchaseInvoice;
using GreenLand.Application.Features.Billing.PurchaseInvoices.Commands.LinkPurchaseInvoiceToGoodsReceipt;
using GreenLand.Application.Features.Billing.PurchaseInvoices.Commands.PostPurchaseInvoice;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.PurchaseInvoices;

/// <summary>
/// <see cref="InventoryCostToJournalHandler"/> (see its own test file) accrues Goods-Received-Not-
/// Invoiced on every real receipt, but nothing on the Billing side ever relieved it before this slice
/// -- the liability only ever grew. These tests prove the closing half of that loop for real: a
/// Purchase Invoice linked to Inventory's own three-way-match record posts Dr GRNI / Cr Payable
/// instead of Dr Expense / Cr Payable, and the GRNI account's own balance genuinely returns to zero
/// once a receipt's accrual and its invoice are both posted -- not just that the two commands each
/// individually succeed.
/// </summary>
public class LinkPurchaseInvoiceToGoodsReceiptCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _fiscalPeriodId;
    private readonly Guid _payableAccountId;
    private readonly Guid _expenseAccountId;
    private readonly Guid _grniAccountId;
    private readonly Guid _inventoryAssetAccountId;
    private readonly Guid _supplierId;
    private readonly Guid _purchaseOrderId;

    public LinkPurchaseInvoiceToGoodsReceiptCommandHandlerTests()
    {
        var currency = Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var january = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var payable = Account.Create("2100", "Accounts Payable", AccountType.Liability, isPostingAccount: true);
        var expense = Account.Create("5000", "Office Supplies Expense", AccountType.Expense, isPostingAccount: true);
        var grni = Account.Create("2110", "Goods Received Not Invoiced", AccountType.Liability, isPostingAccount: true);
        var inventoryAsset = Account.Create("1300", "Inventory", AccountType.Asset, isPostingAccount: true);
        var supplier = GreenLand.Domain.Entities.Billing.Supplier.Create("SUP-1", "Acme Supplies", null, 30);

        // PurchaseInvoiceReference has a real FK to Inventory's own PurchaseOrder (a different
        // Supplier/Warehouse than Billing's -- the two modules' entities are unrelated even though
        // they share one assembly), so a real one is needed here purely to satisfy that constraint.
        var inventorySupplier = GreenLand.Domain.Entities.Inventory.Supplier.Create("ISUP-1", "Acme Supplies (Inventory)");
        var warehouse = Warehouse.Create("WH-1", "Main Warehouse");
        var purchaseOrder = PurchaseOrder.Create("PO-1", inventorySupplier.Id, warehouse.Id);

        _fixture.DbContext.Currencies.Add(currency);
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(january);
        _fixture.DbContext.Accounts.AddRange(payable, expense, grni, inventoryAsset);
        _fixture.DbContext.BillingSuppliers.Add(supplier);
        _fixture.DbContext.Suppliers.Add(inventorySupplier);
        _fixture.DbContext.Warehouses.Add(warehouse);
        _fixture.DbContext.PurchaseOrders.Add(purchaseOrder);
        _fixture.DbContext.SaveChanges();

        _fiscalPeriodId = january.Id;
        _payableAccountId = payable.Id;
        _expenseAccountId = expense.Id;
        _grniAccountId = grni.Id;
        _inventoryAssetAccountId = inventoryAsset.Id;
        _supplierId = supplier.Id;
        _purchaseOrderId = purchaseOrder.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private void MapGrniAccount() =>
        SaveMap(InventoryPostingAccountMap.Create(InventoryPostingPurpose.GoodsReceivedNotInvoiced, _grniAccountId));

    private void SaveMap(InventoryPostingAccountMap map)
    {
        _fixture.DbContext.InventoryPostingAccountMaps.Add(map);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private Guid CreateReference(decimal invoicedAmount = 500m)
    {
        var reference = PurchaseInvoiceReference.Create(_purchaseOrderId, "SUPINV-001", new DateOnly(2026, 1, 20), 10m, invoicedAmount);

        // Posting a linked invoice now requires a clean three-way match; this is what a receipt that
        // reconciles with its invoice looks like (10 units accepted, worth exactly what was invoiced).
        reference.ApplyMatch(10m, invoicedAmount);

        _fixture.DbContext.PurchaseInvoiceReferences.Add(reference);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
        return reference.Id;
    }

    private async Task<Guid> CreateDraftInvoiceAsync(decimal amount = 500m)
    {
        var handler = new CreatePurchaseInvoiceCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);
        var result = await handler.Handle(
            new CreatePurchaseInvoiceCommand(_supplierId, _fiscalPeriodId, new DateOnly(2026, 1, 25), _payableAccountId, _expenseAccountId, null, null, [TestInvoices.PurchaseLine(amount)]),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();
        return result.Value;
    }

    /// <summary>Mimics exactly what <c>InventoryCostToJournalHandler</c> posts for a real receipt
    /// (Dr Inventory Asset / Cr GRNI) -- built directly rather than through the outbox/notification
    /// pipeline, since that handler already has its own dedicated tests; this only needs a real,
    /// already-posted GRNI accrual to clear.</summary>
    private async Task PostReceiptAccrualAsync(decimal amount)
    {
        var entry = JournalEntry.Create(id => $"JE-{id:N}", _fiscalPeriodId, new DateOnly(2026, 1, 15), "Inventory received");
        entry.AddLine(JournalEntryLine.Create(_inventoryAssetAccountId, amount, 0m, "USD", 1m, amount, 0m));
        entry.AddLine(JournalEntryLine.Create(_grniAccountId, 0m, amount, "USD", 1m, 0m, amount));
        entry.SubmitForApproval();
        entry.Approve();
        entry.Post(DateTimeOffset.UtcNow);

        _fixture.DbContext.JournalEntries.Add(entry);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private LinkPurchaseInvoiceToGoodsReceiptCommandHandler CreateLinkHandler() => new(_fixture.DbContext, _fixture.UnitOfWork);
    private PostPurchaseInvoiceCommandHandler CreatePostHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());

    [Fact]
    public async Task Handle_ValidLink_RepointsExpenseAccountToGrniAndSetsReference()
    {
        MapGrniAccount();
        var referenceId = CreateReference();
        var invoiceId = await CreateDraftInvoiceAsync();

        var result = await CreateLinkHandler().Handle(new LinkPurchaseInvoiceToGoodsReceiptCommand(invoiceId, referenceId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var invoice = await _fixture.DbContext.PurchaseInvoices.FirstAsync(i => i.Id == invoiceId);
        Assert.Equal(referenceId, invoice.PurchaseInvoiceReferenceId);
        Assert.Equal(_grniAccountId, invoice.ExpenseAccountId);
    }

    [Fact]
    public async Task Handle_NoGrniAccountConfigured_Fails()
    {
        var referenceId = CreateReference();
        var invoiceId = await CreateDraftInvoiceAsync();

        var result = await CreateLinkHandler().Handle(new LinkPurchaseInvoiceToGoodsReceiptCommand(invoiceId, referenceId), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PurchaseInvoice.GrniAccountNotConfigured", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_NonExistentReference_Fails()
    {
        MapGrniAccount();
        var invoiceId = await CreateDraftInvoiceAsync();

        var result = await CreateLinkHandler().Handle(new LinkPurchaseInvoiceToGoodsReceiptCommand(invoiceId, Guid.NewGuid()), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PurchaseInvoice.InvalidReference", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_ReferenceAlreadyLinkedToAnotherInvoice_Fails()
    {
        MapGrniAccount();
        var referenceId = CreateReference();
        var firstInvoiceId = await CreateDraftInvoiceAsync();
        await CreateLinkHandler().Handle(new LinkPurchaseInvoiceToGoodsReceiptCommand(firstInvoiceId, referenceId), CancellationToken.None);

        var secondInvoiceId = await CreateDraftInvoiceAsync();
        var result = await CreateLinkHandler().Handle(new LinkPurchaseInvoiceToGoodsReceiptCommand(secondInvoiceId, referenceId), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PurchaseInvoice.ReferenceAlreadyLinked", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_AlreadyPostedInvoice_Fails()
    {
        MapGrniAccount();
        var referenceId = CreateReference();
        var invoiceId = await CreateDraftInvoiceAsync();
        await CreatePostHandler().Handle(new PostPurchaseInvoiceCommand(invoiceId), CancellationToken.None);

        var result = await CreateLinkHandler().Handle(new LinkPurchaseInvoiceToGoodsReceiptCommand(invoiceId, referenceId), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PurchaseInvoice.InvalidTransition", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_ThenPost_PostsJournalEntryDebitingGrniCreditingPayable()
    {
        MapGrniAccount();
        var referenceId = CreateReference(500m);
        var invoiceId = await CreateDraftInvoiceAsync(500m);
        await CreateLinkHandler().Handle(new LinkPurchaseInvoiceToGoodsReceiptCommand(invoiceId, referenceId), CancellationToken.None);

        var postResult = await CreatePostHandler().Handle(new PostPurchaseInvoiceCommand(invoiceId), CancellationToken.None);

        Assert.True(postResult.IsSuccess);
        var invoice = await _fixture.DbContext.PurchaseInvoices.FirstAsync(i => i.Id == invoiceId);
        var journalEntry = await _fixture.DbContext.JournalEntries.Include(e => e.Lines).FirstAsync(e => e.Id == invoice.JournalEntryId);

        var grniLine = journalEntry.Lines.Single(l => l.AccountId == _grniAccountId);
        var payableLine = journalEntry.Lines.Single(l => l.AccountId == _payableAccountId);
        Assert.Equal(500m, grniLine.DebitAmount);
        Assert.Equal(500m, payableLine.CreditAmount);
    }

    [Fact]
    public async Task ReceiptThenLinkedInvoice_GrniAccountBalanceReturnsToZero()
    {
        MapGrniAccount();

        // The receipt: Dr Inventory Asset 500 / Cr GRNI 500 -- exactly what InventoryCostToJournalHandler
        // would have posted for a real $500 receipt.
        await PostReceiptAccrualAsync(500m);

        var referenceId = CreateReference(500m);
        var invoiceId = await CreateDraftInvoiceAsync(500m);
        await CreateLinkHandler().Handle(new LinkPurchaseInvoiceToGoodsReceiptCommand(invoiceId, referenceId), CancellationToken.None);
        await CreatePostHandler().Handle(new PostPurchaseInvoiceCommand(invoiceId), CancellationToken.None);

        var grniLines = await _fixture.DbContext.JournalEntryLines.AsNoTracking()
            .Where(l => l.AccountId == _grniAccountId)
            .ToListAsync();

        var netGrniBalance = grniLines.Sum(l => l.CreditAmount) - grniLines.Sum(l => l.DebitAmount);
        Assert.Equal(0m, netGrniBalance);
    }

    public void Dispose() => _fixture.Dispose();
}
