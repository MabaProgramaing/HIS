using GreenLand.Application.Features.Billing.PurchaseInvoices;
using GreenLand.Application.Features.Billing.PurchaseInvoices.Commands.CreatePurchaseInvoice;
using GreenLand.Application.Features.Billing.PurchaseInvoices.Commands.LinkPurchaseInvoiceToGoodsReceipt;
using GreenLand.Application.Features.Billing.PurchaseInvoices.Commands.OverridePurchaseInvoiceMatch;
using GreenLand.Application.Features.Billing.PurchaseInvoices.Commands.PostPurchaseInvoice;
using GreenLand.Application.Features.Billing.SupplierPayments.Commands.RecordSupplierPayment;
using GreenLand.Application.Features.Billing.Suppliers.Commands.SetSupplierProcurementStatus;
using GreenLand.Application.Features.Billing.Suppliers.Queries.ListSupplierInvoiceAccuracy;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.PurchaseInvoices;

/// <summary>
/// Spec §21 (three-way match: show the variance, hold the invoice, allow tolerance, require approval to
/// proceed) and §122/§123 (approved suppliers, blacklist, invoice accuracy). Everything is exercised through
/// the real handlers against a real database, because each rule is only meaningful in the way it stops
/// the next step: a variance that does not actually prevent the post is no control at all.
/// </summary>
public class PurchasingControlsTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new() { GrantedPermissions = ["billing:purchase-invoices:override-match"] };
    private readonly Guid _periodId;
    private readonly Guid _payableId;
    private readonly Guid _expenseId;
    private readonly Guid _grniId;
    private readonly Guid _cashId;
    private readonly Guid _supplierId;
    private readonly Guid _purchaseOrderId;

    public PurchasingControlsTests()
    {
        var year = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var period = FiscalPeriod.Create(year.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var payable = Account.Create("2100", "Accounts Payable", AccountType.Liability, isPostingAccount: true);
        var expense = Account.Create("5000", "Office Supplies Expense", AccountType.Expense, isPostingAccount: true);
        var grni = Account.Create("2110", "Goods Received Not Invoiced", AccountType.Liability, isPostingAccount: true);
        var cash = Account.Create("1010", "Cash", AccountType.Asset, isPostingAccount: true, isCashAccount: true);
        var supplier = GreenLand.Domain.Entities.Billing.Supplier.Create("SUP-1", "Acme Supplies", null, 30);

        var inventorySupplier = GreenLand.Domain.Entities.Inventory.Supplier.Create("ISUP-1", "Acme Supplies (Inventory)");
        var warehouse = Warehouse.Create("WH-1", "Main Warehouse");
        var purchaseOrder = PurchaseOrder.Create("PO-1", inventorySupplier.Id, warehouse.Id);

        _fixture.DbContext.Currencies.Add(Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true));
        _fixture.DbContext.FiscalYears.Add(year);
        _fixture.DbContext.FiscalPeriods.Add(period);
        _fixture.DbContext.Accounts.AddRange(payable, expense, grni, cash);
        _fixture.DbContext.BillingSuppliers.Add(supplier);
        _fixture.DbContext.Suppliers.Add(inventorySupplier);
        _fixture.DbContext.Warehouses.Add(warehouse);
        _fixture.DbContext.PurchaseOrders.Add(purchaseOrder);
        _fixture.DbContext.InventoryPostingAccountMaps.Add(
            InventoryPostingAccountMap.Create(InventoryPostingPurpose.GoodsReceivedNotInvoiced, grni.Id));
        _fixture.DbContext.SaveChanges();

        _periodId = period.Id;
        _payableId = payable.Id;
        _expenseId = expense.Id;
        _grniId = grni.Id;
        _cashId = cash.Id;
        _supplierId = supplier.Id;
        _purchaseOrderId = purchaseOrder.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    // ---------------------------------------------------------------- builders

    /// <summary>10 units, 500.00 invoiced. The accepted figures decide whether that reconciles.</summary>
    private Guid CreateReference(
        decimal acceptedQuantity, decimal acceptedValue, decimal invoicedAmount = 500m, decimal priceTolerance = 0m, string number = "SUPINV-001")
    {
        var reference = PurchaseInvoiceReference.Create(
            _purchaseOrderId, number, new DateOnly(2026, 1, 20), 10m, invoicedAmount, priceTolerance: priceTolerance);
        reference.ApplyMatch(acceptedQuantity, acceptedValue);

        _fixture.DbContext.PurchaseInvoiceReferences.Add(reference);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        return reference.Id;
    }

    private async Task<Guid> CreateDraftAsync(decimal amount = 500m)
    {
        var result = await new CreatePurchaseInvoiceCommandHandler(_fixture.UnitOfWork, _fixture.DbContext).Handle(
            new CreatePurchaseInvoiceCommand(_supplierId, _periodId, new DateOnly(2026, 1, 25), _payableId, _expenseId, null, null, [TestInvoices.PurchaseLine(amount)]),
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        return result.Value;
    }

    private async Task<Guid> CreateLinkedDraftAsync(Guid referenceId, decimal amount = 500m)
    {
        var id = await CreateDraftAsync(amount);

        var link = await new LinkPurchaseInvoiceToGoodsReceiptCommandHandler(_fixture.DbContext, _fixture.UnitOfWork)
            .Handle(new LinkPurchaseInvoiceToGoodsReceiptCommand(id, referenceId), CancellationToken.None);

        Assert.True(link.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        return id;
    }

    private PostPurchaseInvoiceCommandHandler PostHandler() =>
        new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());

    private OverridePurchaseInvoiceMatchCommandHandler OverrideHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, new FakeDateTimeProvider());

    /// <summary>The fixture stamps every row as created by "test-user"; a different creator lets the override be someone else's.</summary>
    private async Task SetCreatorAsync(Guid invoiceId, string creator)
    {
        var invoice = await _fixture.DbContext.PurchaseInvoices.SingleAsync(i => i.Id == invoiceId);
        invoice.CreatedBy = creator;
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private async Task<PurchaseInvoiceStatus> StatusAsync(Guid invoiceId)
    {
        _fixture.DbContext.ChangeTracker.Clear();
        return (await _fixture.DbContext.PurchaseInvoices.SingleAsync(i => i.Id == invoiceId)).Status;
    }

    private async Task SetSupplierStatusAsync(SupplierProcurementStatus status, string? reason = "test")
    {
        var supplier = await _fixture.DbContext.BillingSuppliers.SingleAsync(s => s.Id == _supplierId);
        supplier.SetProcurementStatus(status, reason, DateTimeOffset.UtcNow);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    // ---------------------------------------------------------------- the gate on posting

    [Fact]
    public async Task ACleanMatch_PostsAsBefore()
    {
        var invoiceId = await CreateLinkedDraftAsync(CreateReference(acceptedQuantity: 10m, acceptedValue: 500m));

        var result = await PostHandler().Handle(new PostPurchaseInvoiceCommand(invoiceId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(PurchaseInvoiceStatus.Posted, await StatusAsync(invoiceId));
    }

    /// <summary>The invoice claims 10 units; only 8 were accepted. That has to stop the post, and change nothing.</summary>
    [Fact]
    public async Task AQuantityVariance_HoldsTheInvoiceBack()
    {
        var invoiceId = await CreateLinkedDraftAsync(CreateReference(acceptedQuantity: 8m, acceptedValue: 500m));

        var result = await PostHandler().Handle(new PostPurchaseInvoiceCommand(invoiceId), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PurchaseInvoice.MatchVariance", result.FirstError.Code);
        Assert.Contains("quantity", result.FirstError.Message);
        Assert.Equal(PurchaseInvoiceStatus.Draft, await StatusAsync(invoiceId));
        Assert.Empty(await _fixture.DbContext.JournalEntries.ToListAsync());
    }

    [Fact]
    public async Task APriceVariance_HoldsTheInvoiceBack()
    {
        var invoiceId = await CreateLinkedDraftAsync(CreateReference(acceptedQuantity: 10m, acceptedValue: 400m));

        var result = await PostHandler().Handle(new PostPurchaseInvoiceCommand(invoiceId), CancellationToken.None);

        Assert.Equal("PurchaseInvoice.MatchVariance", result.FirstError.Code);
    }

    /// <summary>A reference nobody has matched yet is not evidence of anything: paying against it is paying blind.</summary>
    [Fact]
    public async Task AnUnmatchedReference_HoldsTheInvoiceBack()
    {
        var reference = PurchaseInvoiceReference.Create(_purchaseOrderId, "SUPINV-U", new DateOnly(2026, 1, 20), 10m, 500m);
        _fixture.DbContext.PurchaseInvoiceReferences.Add(reference);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var invoiceId = await CreateLinkedDraftAsync(reference.Id);

        var result = await PostHandler().Handle(new PostPurchaseInvoiceCommand(invoiceId), CancellationToken.None);

        Assert.Equal("PurchaseInvoice.MatchVariance", result.FirstError.Code);
    }

    /// <summary>The Draft was keyed for a different sum than the supplier invoice it claims to record.</summary>
    [Fact]
    public async Task AnAmountThatDiffersFromTheCapturedInvoice_HoldsTheInvoiceBack()
    {
        var invoiceId = await CreateLinkedDraftAsync(CreateReference(acceptedQuantity: 10m, acceptedValue: 500m), amount: 650m);

        var result = await PostHandler().Handle(new PostPurchaseInvoiceCommand(invoiceId), CancellationToken.None);

        Assert.Equal("PurchaseInvoice.MatchVariance", result.FirstError.Code);
        Assert.Contains("650.00", result.FirstError.Message);
        Assert.Contains("500.00", result.FirstError.Message);
    }

    [Fact]
    public async Task ADifferenceWithinTheReferencesTolerance_IsNotAVariance()
    {
        // Captured at 500 with 2% price tolerance; booking 505 is 1% out, so it is fine.
        var reference = CreateReference(acceptedQuantity: 10m, acceptedValue: 500m, priceTolerance: 0.02m);
        var invoiceId = await CreateLinkedDraftAsync(reference, amount: 505m);

        var result = await PostHandler().Handle(new PostPurchaseInvoiceCommand(invoiceId), CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    /// <summary>Services and expenses have no goods receipt: nothing to match, so nothing to hold.</summary>
    [Fact]
    public async Task AnInvoiceWithNoGoodsReceipt_NeedsNoMatch()
    {
        var invoiceId = await CreateDraftAsync();

        var result = await PostHandler().Handle(new PostPurchaseInvoiceCommand(invoiceId), CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    // ---------------------------------------------------------------- overriding

    [Fact]
    public async Task AnOverride_LetsTheVarianceInvoicePost_AndRecordsWhoAndWhy()
    {
        var invoiceId = await CreateLinkedDraftAsync(CreateReference(acceptedQuantity: 8m, acceptedValue: 500m));
        await SetCreatorAsync(invoiceId, "clerk");

        var overridden = await OverrideHandler().Handle(
            new OverridePurchaseInvoiceMatchCommand(invoiceId, "Supplier short-shipped; credit note agreed"), CancellationToken.None);

        Assert.True(overridden.IsSuccess);

        var invoice = await _fixture.DbContext.PurchaseInvoices.AsNoTracking().SingleAsync(i => i.Id == invoiceId);
        Assert.Equal("Supplier short-shipped; credit note agreed", invoice.MatchOverrideReason);
        Assert.Equal("test-user", invoice.MatchOverriddenBy);
        Assert.NotNull(invoice.MatchOverriddenAt);

        var posted = await PostHandler().Handle(new PostPurchaseInvoiceCommand(invoiceId), CancellationToken.None);
        Assert.True(posted.IsSuccess);
    }

    /// <summary>Segregation of duties (spec §103): whoever keyed the invoice may not wave its variance through.</summary>
    [Fact]
    public async Task TheCreatorOfAnInvoice_CannotOverrideItsVariance()
    {
        var invoiceId = await CreateLinkedDraftAsync(CreateReference(acceptedQuantity: 8m, acceptedValue: 500m));
        // Created by the fixture's user, who is also the one overriding.

        var result = await OverrideHandler().Handle(new OverridePurchaseInvoiceMatchCommand(invoiceId, "ok"), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PurchaseInvoice.OverrideBySameUser", result.FirstError.Code);
    }

    [Fact]
    public async Task ACleanMatch_HasNothingToOverride()
    {
        var invoiceId = await CreateLinkedDraftAsync(CreateReference(acceptedQuantity: 10m, acceptedValue: 500m));
        await SetCreatorAsync(invoiceId, "clerk");

        var result = await OverrideHandler().Handle(new OverridePurchaseInvoiceMatchCommand(invoiceId, "why not"), CancellationToken.None);

        Assert.Equal("PurchaseInvoice.NoVariance", result.FirstError.Code);
    }

    [Fact]
    public async Task AnInvoiceThatIsNotLinked_HasNoMatchToOverride()
    {
        var invoiceId = await CreateDraftAsync();
        await SetCreatorAsync(invoiceId, "clerk");

        var result = await OverrideHandler().Handle(new OverridePurchaseInvoiceMatchCommand(invoiceId, "x"), CancellationToken.None);

        Assert.Equal("PurchaseInvoice.NotLinked", result.FirstError.Code);
    }

    [Fact]
    public async Task TheSameVarianceCannotBeOverriddenTwice()
    {
        var invoiceId = await CreateLinkedDraftAsync(CreateReference(acceptedQuantity: 8m, acceptedValue: 500m));
        await SetCreatorAsync(invoiceId, "clerk");

        await OverrideHandler().Handle(new OverridePurchaseInvoiceMatchCommand(invoiceId, "first"), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var again = await OverrideHandler().Handle(new OverridePurchaseInvoiceMatchCommand(invoiceId, "second"), CancellationToken.None);

        Assert.Equal("PurchaseInvoice.AlreadyOverridden", again.FirstError.Code);
    }

    [Fact]
    public async Task APostedInvoice_CanNoLongerBeOverridden()
    {
        var invoiceId = await CreateDraftAsync();
        await PostHandler().Handle(new PostPurchaseInvoiceCommand(invoiceId), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();
        await SetCreatorAsync(invoiceId, "clerk");

        var result = await OverrideHandler().Handle(new OverridePurchaseInvoiceMatchCommand(invoiceId, "x"), CancellationToken.None);

        Assert.Equal("PurchaseInvoice.InvalidTransition", result.FirstError.Code);
    }

    /// <summary>An override accepted one specific match; linking a different receipt is a different match.</summary>
    [Fact]
    public async Task RelinkingToAnotherReceipt_DiscardsAnEarlierOverride()
    {
        var first = CreateReference(acceptedQuantity: 8m, acceptedValue: 500m, number: "SUPINV-A");
        var second = CreateReference(acceptedQuantity: 7m, acceptedValue: 500m, number: "SUPINV-B");
        var invoiceId = await CreateLinkedDraftAsync(first);
        await SetCreatorAsync(invoiceId, "clerk");
        await OverrideHandler().Handle(new OverridePurchaseInvoiceMatchCommand(invoiceId, "accepted"), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        await new LinkPurchaseInvoiceToGoodsReceiptCommandHandler(_fixture.DbContext, _fixture.UnitOfWork)
            .Handle(new LinkPurchaseInvoiceToGoodsReceiptCommand(invoiceId, second), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var invoice = await _fixture.DbContext.PurchaseInvoices.AsNoTracking().SingleAsync(i => i.Id == invoiceId);
        Assert.Null(invoice.MatchOverriddenAt);

        var result = await PostHandler().Handle(new PostPurchaseInvoiceCommand(invoiceId), CancellationToken.None);
        Assert.Equal("PurchaseInvoice.MatchVariance", result.FirstError.Code);
    }

    // ---------------------------------------------------------------- supplier controls

    [Theory]
    [InlineData(SupplierProcurementStatus.OnHold)]
    [InlineData(SupplierProcurementStatus.Blacklisted)]
    public async Task ASupplierNotApproved_CannotHaveNewInvoices(SupplierProcurementStatus status)
    {
        await SetSupplierStatusAsync(status, "audit finding");

        var result = await new CreatePurchaseInvoiceCommandHandler(_fixture.UnitOfWork, _fixture.DbContext).Handle(
            new CreatePurchaseInvoiceCommand(_supplierId, _periodId, new DateOnly(2026, 1, 25), _payableId, _expenseId, null, null, [TestInvoices.PurchaseLine(100m)]),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PurchaseInvoice.SupplierNotApproved", result.FirstError.Code);
        Assert.Contains("audit finding", result.FirstError.Message);
    }

    /// <summary>A hold placed after an invoice was already keyed still stops it going out.</summary>
    [Fact]
    public async Task ADraftRaisedBeforeAHold_CannotBePosted()
    {
        var invoiceId = await CreateDraftAsync();
        await SetSupplierStatusAsync(SupplierProcurementStatus.OnHold, "under review");

        var result = await PostHandler().Handle(new PostPurchaseInvoiceCommand(invoiceId), CancellationToken.None);

        Assert.Equal("PurchaseInvoice.SupplierNotApproved", result.FirstError.Code);
        Assert.Equal(PurchaseInvoiceStatus.Draft, await StatusAsync(invoiceId));
    }

    [Fact]
    public async Task ASupplierNotApproved_CannotBePaid()
    {
        var invoiceId = await CreateDraftAsync();
        await PostHandler().Handle(new PostPurchaseInvoiceCommand(invoiceId), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();
        await SetSupplierStatusAsync(SupplierProcurementStatus.Blacklisted, "fraud investigation");

        var result = await new RecordSupplierPaymentCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider()).Handle(
            new RecordSupplierPaymentCommand(
                _supplierId, _periodId, new DateOnly(2026, 1, 28), _cashId, null,
                [new SupplierPaymentAllocationInput(invoiceId, 500m)]),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("SupplierPayment.SupplierNotApproved", result.FirstError.Code);
    }

    [Fact]
    public async Task ReApproving_LiftsTheHold()
    {
        await SetSupplierStatusAsync(SupplierProcurementStatus.OnHold, "under review");
        await SetSupplierStatusAsync(SupplierProcurementStatus.Approved, reason: null);

        var invoiceId = await CreateDraftAsync();

        Assert.NotEqual(Guid.Empty, invoiceId);
        var supplier = await _fixture.DbContext.BillingSuppliers.AsNoTracking().SingleAsync(s => s.Id == _supplierId);
        Assert.Null(supplier.ProcurementStatusReason);
    }

    [Fact]
    public async Task TheStatusCommand_PersistsTheStatusReasonAndWhen()
    {
        var result = await new SetSupplierProcurementStatusCommandHandler(_fixture.UnitOfWork, new FakeDateTimeProvider()).Handle(
            new SetSupplierProcurementStatusCommand(_supplierId, SupplierProcurementStatus.Blacklisted, "duplicate billing"),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();
        var supplier = await _fixture.DbContext.BillingSuppliers.AsNoTracking().SingleAsync(s => s.Id == _supplierId);
        Assert.Equal(SupplierProcurementStatus.Blacklisted, supplier.ProcurementStatus);
        Assert.Equal("duplicate billing", supplier.ProcurementStatusReason);
        Assert.NotNull(supplier.ProcurementStatusChangedAt);
    }

    [Fact]
    public async Task TheStatusCommand_ForAnUnknownSupplier_IsNotFound()
    {
        var result = await new SetSupplierProcurementStatusCommandHandler(_fixture.UnitOfWork, new FakeDateTimeProvider()).Handle(
            new SetSupplierProcurementStatusCommand(Guid.NewGuid(), SupplierProcurementStatus.OnHold, "x"), CancellationToken.None);

        Assert.Equal("Supplier.NotFound", result.FirstError.Code);
    }

    [Theory]
    [InlineData(SupplierProcurementStatus.OnHold, null, false)]
    [InlineData(SupplierProcurementStatus.Blacklisted, "  ", false)]
    [InlineData(SupplierProcurementStatus.OnHold, "under review", true)]
    [InlineData(SupplierProcurementStatus.Approved, null, true)]
    public void HoldingOrBlacklisting_NeedsAReason(SupplierProcurementStatus status, string? reason, bool valid)
    {
        var result = new SetSupplierProcurementStatusCommandValidator()
            .Validate(new SetSupplierProcurementStatusCommand(Guid.NewGuid(), status, reason));

        Assert.Equal(valid, result.IsValid);
    }

    // ---------------------------------------------------------------- invoice accuracy

    [Fact]
    public async Task InvoiceAccuracy_CountsCleanOverriddenAndOpenMatchesSeparately()
    {
        var clean = await CreateLinkedDraftAsync(CreateReference(10m, 500m, number: "R-CLEAN"));

        var overridden = await CreateLinkedDraftAsync(CreateReference(8m, 500m, number: "R-OVER"));
        await SetCreatorAsync(overridden, "clerk");
        await OverrideHandler().Handle(new OverridePurchaseInvoiceMatchCommand(overridden, "agreed"), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        await CreateLinkedDraftAsync(CreateReference(6m, 500m, number: "R-OPEN"));
        await CreateDraftAsync();   // not linked: outside the measure

        var result = await new ListSupplierInvoiceAccuracyQueryHandler(_fixture.DbContext)
            .Handle(new ListSupplierInvoiceAccuracyQuery(), CancellationToken.None);

        var row = Assert.Single(result.Value);
        Assert.Equal(4, row.InvoicesConsidered);
        Assert.Equal(3, row.Linked);
        Assert.Equal(1, row.CleanMatches);
        Assert.Equal(1, row.Overridden);
        Assert.Equal(1, row.OpenVariances);
        Assert.Equal(33.3m, row.AccuracyPercent);
        Assert.NotEqual(Guid.Empty, clean);
    }

    /// <summary>No goods-received invoices is "no data", not a 0% supplier.</summary>
    [Fact]
    public async Task ASupplierWithNothingToMatch_HasNoAccuracyFigure()
    {
        await CreateDraftAsync();

        var result = await new ListSupplierInvoiceAccuracyQueryHandler(_fixture.DbContext)
            .Handle(new ListSupplierInvoiceAccuracyQuery(), CancellationToken.None);

        Assert.Null(Assert.Single(result.Value).AccuracyPercent);
    }

    public void Dispose() => _fixture.Dispose();
}

/// <summary>The policy in isolation: pure decisions, no database.</summary>
public class PurchaseMatchPolicyTests
{
    private static PurchaseInvoice LinkedInvoice(decimal amount, Guid? referenceId = null)
    {
        var invoice = TestInvoices.Purchase(
            _ => "PINV-1", Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2026, 1, 25), Guid.NewGuid(), Guid.NewGuid(), amount, null);
        invoice.LinkToGoodsReceipt(referenceId ?? Guid.NewGuid(), Guid.NewGuid());
        return invoice;
    }

    private static PurchaseInvoiceReference Reference(decimal acceptedQuantity, decimal acceptedValue, decimal priceTolerance = 0m)
    {
        var reference = PurchaseInvoiceReference.Create(
            Guid.NewGuid(), "S-1", new DateOnly(2026, 1, 20), 10m, 500m, priceTolerance: priceTolerance);
        reference.ApplyMatch(acceptedQuantity, acceptedValue);
        return reference;
    }

    private static readonly Guid ItemA = Guid.NewGuid();
    private static readonly Guid ItemB = Guid.NewGuid();

    private static PurchaseInvoice LinkedGoodsInvoice(params (Guid ItemId, decimal Quantity, decimal UnitPrice)[] lines)
    {
        var invoice = PurchaseInvoice.Create(_ => "PINV-1", Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2026, 1, 25), Guid.NewGuid(), Guid.NewGuid());
        invoice.SetLines(lines.Select(l => new InvoiceLineDraft(l.ItemId, null, l.Quantity, l.UnitPrice)).ToList());
        invoice.LinkToGoodsReceipt(Guid.NewGuid(), Guid.NewGuid());
        return invoice;
    }

    [Fact]
    public void LineByLine_AgreeingWithTheReceipt_IsClean()
    {
        var result = PurchaseMatchPolicy.Evaluate(
            LinkedGoodsInvoice((ItemA, 6m, 50m), (ItemB, 4m, 50m)), Reference(10m, 500m),
            [new PurchaseMatchReceiptLine(ItemA, 6m, 50m), new PurchaseMatchReceiptLine(ItemB, 4m, 50m)]);

        Assert.Equal(PurchaseMatchOutcome.Clean, result.Outcome);
    }

    /// <summary>The totals agree -- 10 units, 500 -- but each line is wrong the opposite way; only the lines show it.</summary>
    [Fact]
    public void LineByLine_QuantitiesWrongInOppositeDirections_AreCaughtEvenThoughTheTotalsAgree()
    {
        var result = PurchaseMatchPolicy.Evaluate(
            LinkedGoodsInvoice((ItemA, 6m, 50m), (ItemB, 4m, 50m)), Reference(10m, 500m),
            [new PurchaseMatchReceiptLine(ItemA, 4m, 50m), new PurchaseMatchReceiptLine(ItemB, 6m, 50m)]);

        Assert.Equal(PurchaseMatchOutcome.Variance, result.Outcome);
        Assert.Equal(2, result.Problems.Count);
        Assert.Contains("Line 1 bills 6 but 4 were received", result.Detail);
    }

    [Fact]
    public void LineByLine_PricesWrongInOppositeDirections_AreCaught()
    {
        var result = PurchaseMatchPolicy.Evaluate(
            LinkedGoodsInvoice((ItemA, 5m, 60m), (ItemB, 5m, 40m)), Reference(10m, 500m),
            [new PurchaseMatchReceiptLine(ItemA, 5m, 50m), new PurchaseMatchReceiptLine(ItemB, 5m, 50m)]);

        Assert.Equal(PurchaseMatchOutcome.Variance, result.Outcome);
        Assert.Contains("Line 1 is priced at 60.00 a unit but was received at 50.00", result.Detail);
        Assert.Contains("Line 2 is priced at 40.00", result.Detail);
    }

    [Fact]
    public void LineByLine_AnItemTheReceiptNeverTookIn_IsCaught()
    {
        var result = PurchaseMatchPolicy.Evaluate(
            LinkedGoodsInvoice((ItemA, 10m, 50m)), Reference(10m, 500m), [new PurchaseMatchReceiptLine(ItemB, 10m, 50m)]);

        Assert.Contains("Line 1 bills an item the goods receipt did not take in.", result.Detail);
    }

    [Fact]
    public void NoReference_MeansNothingToMatch()
    {
        var invoice = TestInvoices.Purchase(_ => "PINV-1", Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2026, 1, 25), Guid.NewGuid(), Guid.NewGuid(), 500m, null);

        var result = PurchaseMatchPolicy.Evaluate(invoice, null);

        Assert.Equal(PurchaseMatchOutcome.NotApplicable, result.Outcome);
        Assert.True(result.MayPost);
    }

    [Fact]
    public void AgreeingFigures_AreClean()
    {
        var result = PurchaseMatchPolicy.Evaluate(LinkedInvoice(500m), Reference(10m, 500m));

        Assert.Equal(PurchaseMatchOutcome.Clean, result.Outcome);
        Assert.Null(result.Detail);
    }

    [Theory]
    [InlineData(8, 500)]
    [InlineData(10, 400)]
    [InlineData(8, 400)]
    public void AnyDisagreementBeyondTolerance_IsAVarianceThatMayNotPost(int acceptedQuantity, int acceptedValue)
    {
        var result = PurchaseMatchPolicy.Evaluate(LinkedInvoice(500m), Reference(acceptedQuantity, acceptedValue));

        Assert.Equal(PurchaseMatchOutcome.Variance, result.Outcome);
        Assert.False(result.MayPost);
        Assert.NotNull(result.Detail);
    }

    [Fact]
    public void AMissingReference_IsAVarianceNotASilentPass()
    {
        var result = PurchaseMatchPolicy.Evaluate(LinkedInvoice(500m), reference: null);

        Assert.Equal(PurchaseMatchOutcome.Variance, result.Outcome);
    }

    [Fact]
    public void AVarianceThatHasBeenOverridden_MayPostButRemainsVisible()
    {
        var invoice = LinkedInvoice(500m);
        invoice.OverrideMatch("agreed with supplier", "manager", DateTimeOffset.UtcNow);

        var result = PurchaseMatchPolicy.Evaluate(invoice, Reference(8m, 500m));

        Assert.Equal(PurchaseMatchOutcome.Overridden, result.Outcome);
        Assert.True(result.MayPost);
        Assert.NotNull(result.Detail);
    }

    [Fact]
    public void AnOverride_OfAMatchThatIsNowClean_IsJustClean()
    {
        var invoice = LinkedInvoice(500m);
        invoice.OverrideMatch("agreed", "manager", DateTimeOffset.UtcNow);

        Assert.Equal(PurchaseMatchOutcome.Clean, PurchaseMatchPolicy.Evaluate(invoice, Reference(10m, 500m)).Outcome);
    }
}
