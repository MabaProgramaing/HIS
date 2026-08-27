using GreenLand.Application.Features.Billing.Reports.Queries.GetArReconciliation;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Tests.Features.Billing.Reports;

public class GetArReconciliationQueryHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _fiscalPeriodId;
    private readonly Guid _receivableId;
    private readonly Guid _revenueId;
    private readonly Guid _cashId;

    public GetArReconciliationQueryHandlerTests()
    {
        var currency = Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var fiscalPeriod = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var receivable = Account.Create("1200", "Accounts Receivable", AccountType.Asset, isPostingAccount: true);
        var revenue = Account.Create("4000", "Sales Revenue", AccountType.Revenue, isPostingAccount: true);
        var cash = Account.Create("1010", "Cash", AccountType.Asset, isPostingAccount: true);

        _fixture.DbContext.Currencies.Add(currency);
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(fiscalPeriod);
        _fixture.DbContext.Accounts.AddRange(receivable, revenue, cash);
        _fixture.DbContext.SaveChanges();

        _fiscalPeriodId = fiscalPeriod.Id;
        _receivableId = receivable.Id;
        _revenueId = revenue.Id;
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

    private GetArReconciliationQueryHandler CreateHandler() => new(_fixture.DbContext);

    [Fact]
    public async Task Handle_InvoiceAndMatchingPaymentEntry_SubledgerMatchesGlWithNoDifference()
    {
        var invoiceEntry = PostEntry(e =>
        {
            e.AddLine(JournalEntryLine.Create(_receivableId, 500m, 0m, "USD", 1m, 500m, 0m));
            e.AddLine(JournalEntryLine.Create(_revenueId, 0m, 500m, "USD", 1m, 0m, 500m));
        });

        var customer = Customer.Create("CUST1", "Acme Corp", null, 5000m, 30);
        var invoice = SalesInvoice.Create(id => $"INV-{id:N}", customer.Id, _fiscalPeriodId, new DateOnly(2026, 1, 10), _receivableId, _revenueId, 500m);
        invoice.MarkPosted(invoiceEntry.Id);
        invoice.ApplyPayment(200m);

        var paymentEntry = PostEntry(e =>
        {
            e.AddLine(JournalEntryLine.Create(_cashId, 200m, 0m, "USD", 1m, 200m, 0m));
            e.AddLine(JournalEntryLine.Create(_receivableId, 0m, 200m, "USD", 1m, 0m, 200m));
        });

        _fixture.DbContext.Customers.Add(customer);
        _fixture.DbContext.JournalEntries.AddRange(invoiceEntry, paymentEntry);
        _fixture.DbContext.SalesInvoices.Add(invoice);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new GetArReconciliationQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var line = Assert.Single(result.Value.Lines);
        Assert.Equal(300m, line.SubledgerBalance);
        Assert.Equal(300m, line.GlBalance);
        Assert.Equal(0m, line.Difference);
        Assert.Equal(0m, result.Value.TotalDifference);
    }

    [Fact]
    public async Task Handle_ManualJournalEntryBypassingSubledger_ExposesRealDifference()
    {
        var invoiceEntry = PostEntry(e =>
        {
            e.AddLine(JournalEntryLine.Create(_receivableId, 500m, 0m, "USD", 1m, 500m, 0m));
            e.AddLine(JournalEntryLine.Create(_revenueId, 0m, 500m, "USD", 1m, 0m, 500m));
        });

        var customer = Customer.Create("CUST1", "Acme Corp", null, 5000m, 30);
        var invoice = SalesInvoice.Create(id => $"INV-{id:N}", customer.Id, _fiscalPeriodId, new DateOnly(2026, 1, 10), _receivableId, _revenueId, 500m);
        invoice.MarkPosted(invoiceEntry.Id);

        // A manual/out-of-band entry that touches the receivable account directly without going
        // through the payment/credit-note commands that would also update the invoice's Balance --
        // exactly the kind of drift spec §88 reconciliation exists to catch.
        var manualEntry = PostEntry(e =>
        {
            e.AddLine(JournalEntryLine.Create(_cashId, 100m, 0m, "USD", 1m, 100m, 0m));
            e.AddLine(JournalEntryLine.Create(_receivableId, 0m, 100m, "USD", 1m, 0m, 100m));
        });

        _fixture.DbContext.Customers.Add(customer);
        _fixture.DbContext.JournalEntries.AddRange(invoiceEntry, manualEntry);
        _fixture.DbContext.SalesInvoices.Add(invoice);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new GetArReconciliationQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var line = Assert.Single(result.Value.Lines);
        Assert.Equal(500m, line.SubledgerBalance);
        Assert.Equal(400m, line.GlBalance);
        Assert.Equal(100m, line.Difference);
    }

    public void Dispose() => _fixture.Dispose();
}
