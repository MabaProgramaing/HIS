using GreenLand.Application.Features.Billing.Reports.Queries.GetApReconciliation;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Tests.Features.Billing.Reports;

public class GetApReconciliationQueryHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _fiscalPeriodId;
    private readonly Guid _payableId;
    private readonly Guid _expenseId;
    private readonly Guid _cashId;

    public GetApReconciliationQueryHandlerTests()
    {
        var currency = Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var fiscalPeriod = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var payable = Account.Create("2100", "Accounts Payable", AccountType.Liability, isPostingAccount: true);
        var expense = Account.Create("5000", "Operating Expense", AccountType.Expense, isPostingAccount: true);
        var cash = Account.Create("1010", "Cash", AccountType.Asset, isPostingAccount: true);

        _fixture.DbContext.Currencies.Add(currency);
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(fiscalPeriod);
        _fixture.DbContext.Accounts.AddRange(payable, expense, cash);
        _fixture.DbContext.SaveChanges();

        _fiscalPeriodId = fiscalPeriod.Id;
        _payableId = payable.Id;
        _expenseId = expense.Id;
        _cashId = cash.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private JournalEntry PostEntry(Action<JournalEntry> addLines)
    {
        var entry = JournalEntry.Create(id => $"JE-{id:N}", _fiscalPeriodId, new DateOnly(2026, 1, 10));
        addLines(entry);
        entry.SubmitForApproval();
        entry.Approve();
        entry.Post(DateTimeOffset.UtcNow);
        return entry;
    }

    private GetApReconciliationQueryHandler CreateHandler() => new(_fixture.DbContext);

    [Fact]
    public async Task Handle_InvoiceAndMatchingPaymentEntry_SubledgerMatchesGlWithNoDifference()
    {
        var invoiceEntry = PostEntry(e =>
        {
            e.AddLine(JournalEntryLine.Create(_expenseId, 300m, 0m, "USD", 1m, 300m, 0m));
            e.AddLine(JournalEntryLine.Create(_payableId, 0m, 300m, "USD", 1m, 0m, 300m));
        });

        var supplier = Supplier.Create("SUP1", "Acme Supplies", null, 30);
        var invoice = PurchaseInvoice.Create(id => $"PINV-{id:N}", supplier.Id, _fiscalPeriodId, new DateOnly(2026, 1, 10), _payableId, _expenseId, 300m);
        invoice.MarkPosted(invoiceEntry.Id);
        invoice.ApplyPayment(120m);

        var paymentEntry = PostEntry(e =>
        {
            e.AddLine(JournalEntryLine.Create(_payableId, 120m, 0m, "USD", 1m, 120m, 0m));
            e.AddLine(JournalEntryLine.Create(_cashId, 0m, 120m, "USD", 1m, 0m, 120m));
        });

        _fixture.DbContext.BillingSuppliers.Add(supplier);
        _fixture.DbContext.JournalEntries.AddRange(invoiceEntry, paymentEntry);
        _fixture.DbContext.PurchaseInvoices.Add(invoice);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new GetApReconciliationQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var line = Assert.Single(result.Value.Lines);
        Assert.Equal(180m, line.SubledgerBalance);
        Assert.Equal(180m, line.GlBalance);
        Assert.Equal(0m, line.Difference);
    }

    [Fact]
    public async Task Handle_ManualJournalEntryBypassingSubledger_ExposesRealDifference()
    {
        var invoiceEntry = PostEntry(e =>
        {
            e.AddLine(JournalEntryLine.Create(_expenseId, 300m, 0m, "USD", 1m, 300m, 0m));
            e.AddLine(JournalEntryLine.Create(_payableId, 0m, 300m, "USD", 1m, 0m, 300m));
        });

        var supplier = Supplier.Create("SUP1", "Acme Supplies", null, 30);
        var invoice = PurchaseInvoice.Create(id => $"PINV-{id:N}", supplier.Id, _fiscalPeriodId, new DateOnly(2026, 1, 10), _payableId, _expenseId, 300m);
        invoice.MarkPosted(invoiceEntry.Id);

        var manualEntry = PostEntry(e =>
        {
            e.AddLine(JournalEntryLine.Create(_payableId, 50m, 0m, "USD", 1m, 50m, 0m));
            e.AddLine(JournalEntryLine.Create(_cashId, 0m, 50m, "USD", 1m, 0m, 50m));
        });

        _fixture.DbContext.BillingSuppliers.Add(supplier);
        _fixture.DbContext.JournalEntries.AddRange(invoiceEntry, manualEntry);
        _fixture.DbContext.PurchaseInvoices.Add(invoice);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new GetApReconciliationQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var line = Assert.Single(result.Value.Lines);
        Assert.Equal(300m, line.SubledgerBalance);
        Assert.Equal(250m, line.GlBalance);
        Assert.Equal(50m, line.Difference);
    }

    public void Dispose() => _fixture.Dispose();
}
