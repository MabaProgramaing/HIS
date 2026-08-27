using GreenLand.Application.Features.Billing.SalesInvoices.Queries.ListSalesInvoices;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Tests.Features.Billing.SalesInvoices;

/// <summary>Exercises the actual EF query translation via SQLite, not just build-time compilation --
/// this is exactly the kind of test that would have caught the original bug here: an OrderByDescending
/// placed after the DTO projection compiled fine but threw InvalidOperationException at runtime
/// because EF couldn't translate ordering by a member of a record just constructed in the same query.</summary>
public class ListSalesInvoicesQueryHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    public ListSalesInvoicesQueryHandlerTests()
    {
        var customerA = Customer.Create("CUSTA", "Acme Corp", null, 5000m, 30);
        var customerB = Customer.Create("CUSTB", "Beta LLC", null, 5000m, 30);
        var receivable = Account.Create("1200", "Accounts Receivable", AccountType.Asset, isPostingAccount: true);
        var revenue = Account.Create("4000", "Sales Revenue", AccountType.Revenue, isPostingAccount: true);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var fiscalPeriod = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));

        // Full GUID as the number suffix here (unlike production's last-8-chars scheme) so two
        // invoices created back-to-back in the same test can never collide on the unique Number
        // index -- Version 7 GUIDs are time-ordered, so their *first* hex chars (not last) collide
        // when created within the same millisecond, which is exactly what a naive [..8] slice hit.
        var earlierInvoice = SalesInvoice.Create(
            id => $"INV-{id:N}", customerA.Id, fiscalPeriod.Id, new DateOnly(2026, 1, 5), receivable.Id, revenue.Id, 100m);
        var laterInvoice = SalesInvoice.Create(
            id => $"INV-{id:N}", customerB.Id, fiscalPeriod.Id, new DateOnly(2026, 1, 20), receivable.Id, revenue.Id, 200m);

        _fixture.DbContext.Customers.AddRange(customerA, customerB);
        _fixture.DbContext.Accounts.AddRange(receivable, revenue);
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(fiscalPeriod);
        _fixture.DbContext.SalesInvoices.AddRange(earlierInvoice, laterInvoice);
        _fixture.DbContext.SaveChanges();

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private ListSalesInvoicesQueryHandler CreateHandler() => new(_fixture.DbContext);

    [Fact]
    public async Task Handle_ReturnsInvoicesNewestFirstWithCustomerNames()
    {
        var result = await CreateHandler().Handle(new ListSalesInvoicesQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Count);
        Assert.Equal("CUSTB", result.Value[0].CustomerCode);
        Assert.Equal("Beta LLC", result.Value[0].CustomerName);
        Assert.Equal("CUSTA", result.Value[1].CustomerCode);
    }

    public void Dispose() => _fixture.Dispose();
}
