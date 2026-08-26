using GreenLand.Application.Features.Billing.Reports.Queries.GetApAgingReport;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Tests.Features.Billing.Reports;

public class GetApAgingReportQueryHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _fiscalPeriodId;
    private readonly Guid _payableId;
    private readonly Guid _expenseId;

    public GetApAgingReportQueryHandlerTests()
    {
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var fiscalPeriod = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var payable = Account.Create("2100", "Accounts Payable", AccountType.Liability, isPostingAccount: true);
        var expense = Account.Create("5000", "Operating Expense", AccountType.Expense, isPostingAccount: true);

        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(fiscalPeriod);
        _fixture.DbContext.Accounts.AddRange(payable, expense);
        _fixture.DbContext.SaveChanges();

        _fiscalPeriodId = fiscalPeriod.Id;
        _payableId = payable.Id;
        _expenseId = expense.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private GetApAgingReportQueryHandler CreateHandler() => new(_fixture.DbContext, new FakeDateTimeProvider());

    private PurchaseInvoice CreatePostedInvoice(Guid supplierId, DateOnly invoiceDate, decimal amount)
    {
        var invoice = PurchaseInvoice.Create(id => $"PINV-{id:N}", supplierId, _fiscalPeriodId, invoiceDate, _payableId, _expenseId, amount);
        invoice.MarkPosted(Guid.NewGuid());
        return invoice;
    }

    [Fact]
    public async Task Handle_InvoicesAcrossBuckets_ClassifiesEachByDaysPastDue()
    {
        var supplier = Supplier.Create("SUP1", "Acme Supplies", null, 15);

        // 15-day terms. Due 2026-01-16 -- 30 days overdue by 2026-02-15 -> over90? Let's use dates
        // that land cleanly: due 2025-12-17 -- 60 days before 2026-02-15 -> 31-60 bucket.
        var invoice31To60 = CreatePostedInvoice(supplier.Id, new DateOnly(2025, 12, 2), 300m);
        // Due 2026-02-20 -- not yet due as of 2026-02-15 -> Current bucket.
        var invoiceCurrent = CreatePostedInvoice(supplier.Id, new DateOnly(2026, 2, 5), 80m);

        _fixture.DbContext.BillingSuppliers.Add(supplier);
        _fixture.DbContext.PurchaseInvoices.AddRange(invoice31To60, invoiceCurrent);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new GetApAgingReportQuery(new DateOnly(2026, 2, 15)), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var line = Assert.Single(result.Value.Lines);
        Assert.Equal(supplier.Id, line.SupplierId);
        Assert.Equal(80m, line.Buckets.Current);
        Assert.Equal(0m, line.Buckets.Days1To30);
        Assert.Equal(300m, line.Buckets.Days31To60);
        Assert.Equal(0m, line.Buckets.Days61To90);
        Assert.Equal(0m, line.Buckets.Over90);
        Assert.Equal(380m, line.Buckets.Total);
        Assert.Equal(380m, result.Value.Totals.Total);
    }

    [Fact]
    public async Task Handle_PaidInvoice_ExcludedFromReport()
    {
        var supplier = Supplier.Create("SUP1", "Acme Supplies", null, 15);
        var invoice = CreatePostedInvoice(supplier.Id, new DateOnly(2026, 1, 1), 100m);
        invoice.ApplyPayment(100m);

        _fixture.DbContext.BillingSuppliers.Add(supplier);
        _fixture.DbContext.PurchaseInvoices.Add(invoice);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new GetApAgingReportQuery(new DateOnly(2026, 3, 1)), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value.Lines);
    }

    public void Dispose() => _fixture.Dispose();
}
