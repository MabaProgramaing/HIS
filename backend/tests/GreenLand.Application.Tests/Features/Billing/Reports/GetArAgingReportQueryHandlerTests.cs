using GreenLand.Application.Features.Billing.Reports.Queries.GetArAgingReport;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Tests.Features.Billing.Reports;

public class GetArAgingReportQueryHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _fiscalPeriodId;
    private readonly Guid _receivableId;
    private readonly Guid _revenueId;

    public GetArAgingReportQueryHandlerTests()
    {
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var fiscalPeriod = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var receivable = Account.Create("1200", "Accounts Receivable", AccountType.Asset, isPostingAccount: true);
        var revenue = Account.Create("4000", "Sales Revenue", AccountType.Revenue, isPostingAccount: true);

        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(fiscalPeriod);
        _fixture.DbContext.Accounts.AddRange(receivable, revenue);
        _fixture.DbContext.SaveChanges();

        _fiscalPeriodId = fiscalPeriod.Id;
        _receivableId = receivable.Id;
        _revenueId = revenue.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private GetArAgingReportQueryHandler CreateHandler() => new(_fixture.DbContext, new FakeDateTimeProvider());

    private SalesInvoice CreatePostedInvoice(Guid customerId, DateOnly invoiceDate, decimal amount)
    {
        var invoice = SalesInvoice.Create(id => $"INV-{id:N}", customerId, _fiscalPeriodId, invoiceDate, _receivableId, _revenueId, amount);
        invoice.MarkPosted(Guid.NewGuid());
        return invoice;
    }

    [Fact]
    public async Task Handle_InvoicesAcrossBuckets_ClassifiesEachByDaysPastDue()
    {
        // 30-day payment terms. As-of 2026-03-01.
        var customer = Customer.Create("CUST1", "Acme Corp", null, 0m, 30);

        // Due 2026-01-30 (invoice date + 30 days) -- 30 days overdue by 2026-03-01 -> 1-30 bucket.
        var invoice1To30 = CreatePostedInvoice(customer.Id, new DateOnly(2025, 12, 31), 100m);
        // Due 2025-12-15 -- 76 days overdue -> 61-90 bucket.
        var invoice61To90 = CreatePostedInvoice(customer.Id, new DateOnly(2025, 11, 15), 200m);
        // Due 2026-03-15 -- not yet due -> Current bucket.
        var invoiceCurrent = CreatePostedInvoice(customer.Id, new DateOnly(2026, 2, 13), 50m);

        _fixture.DbContext.Customers.Add(customer);
        _fixture.DbContext.SalesInvoices.AddRange(invoice1To30, invoice61To90, invoiceCurrent);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new GetArAgingReportQuery(new DateOnly(2026, 3, 1)), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var line = Assert.Single(result.Value.Lines);
        Assert.Equal(customer.Id, line.CustomerId);
        Assert.Equal(50m, line.Buckets.Current);
        Assert.Equal(100m, line.Buckets.Days1To30);
        Assert.Equal(0m, line.Buckets.Days31To60);
        Assert.Equal(200m, line.Buckets.Days61To90);
        Assert.Equal(0m, line.Buckets.Over90);
        Assert.Equal(350m, line.Buckets.Total);
        Assert.Equal(350m, result.Value.Totals.Total);
    }

    [Fact]
    public async Task Handle_PaidInvoice_ExcludedFromReport()
    {
        var customer = Customer.Create("CUST1", "Acme Corp", null, 0m, 30);
        var invoice = CreatePostedInvoice(customer.Id, new DateOnly(2026, 1, 1), 100m);
        invoice.ApplyPayment(100m);

        _fixture.DbContext.Customers.Add(customer);
        _fixture.DbContext.SalesInvoices.Add(invoice);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new GetArAgingReportQuery(new DateOnly(2026, 3, 1)), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value.Lines);
    }

    [Fact]
    public async Task Handle_PartiallyPaidInvoice_ShowsOnlyRemainingBalance()
    {
        var customer = Customer.Create("CUST1", "Acme Corp", null, 0m, 30);
        var invoice = CreatePostedInvoice(customer.Id, new DateOnly(2026, 2, 1), 100m);
        invoice.ApplyPayment(40m);

        _fixture.DbContext.Customers.Add(customer);
        _fixture.DbContext.SalesInvoices.Add(invoice);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new GetArAgingReportQuery(new DateOnly(2026, 2, 5)), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var line = Assert.Single(result.Value.Lines);
        Assert.Equal(60m, line.Buckets.Total);
    }

    public void Dispose() => _fixture.Dispose();
}
