using GreenLand.Application.Features.Billing.Salespeople.Queries.GetSalespersonPerformance;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Tests.Features.Billing.Salespeople;

/// <summary>Proves the revenue/commission arithmetic for real -- a realistic mix of Draft (not
/// revenue yet), Posted/PartiallyPaid/Paid (revenue), Cancelled/Voided (never was), and a
/// different-fiscal-period invoice (out of scope), then asserts the exact resulting sum and
/// commission -- the same "prove it for real" bar this session's other aggregation-shaped handlers
/// set.</summary>
public class GetSalespersonPerformanceQueryHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _salespersonId;
    private readonly Guid _januaryId;

    public GetSalespersonPerformanceQueryHandlerTests()
    {
        var customer = Customer.Create("CUST1", "Acme Corp", null, 5000m, 30);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var january = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var february = FiscalPeriod.Create(fiscalYear.Id, "February", new DateOnly(2026, 2, 1), new DateOnly(2026, 2, 28));
        var receivable = Account.Create("1200", "Accounts Receivable", AccountType.Asset, isPostingAccount: true);
        var revenue = Account.Create("4000", "Sales Revenue", AccountType.Revenue, isPostingAccount: true);
        var salesperson = Salesperson.Create("SP1", "Jane Rep", null, 10m);

        SalesInvoice CreateInvoice(decimal amount) => SalesInvoice.Create(
            id => $"INV-{id:N}", customer.Id, january.Id, new DateOnly(2026, 1, 15), receivable.Id, revenue.Id, amount);

        var draft = CreateInvoice(100m);
        draft.AssignSalesperson(salesperson.Id);

        var posted = CreateInvoice(500m);
        posted.AssignSalesperson(salesperson.Id);
        posted.MarkPosted(Guid.NewGuid());

        var partiallyPaid = CreateInvoice(300m);
        partiallyPaid.AssignSalesperson(salesperson.Id);
        partiallyPaid.MarkPosted(Guid.NewGuid());
        partiallyPaid.ApplyPayment(100m);

        var paid = CreateInvoice(200m);
        paid.AssignSalesperson(salesperson.Id);
        paid.MarkPosted(Guid.NewGuid());
        paid.ApplyPayment(200m);

        var voided = CreateInvoice(9000m);
        voided.AssignSalesperson(salesperson.Id);
        voided.MarkPosted(Guid.NewGuid());
        voided.MarkVoided(Guid.NewGuid());

        var cancelled = CreateInvoice(9000m);
        cancelled.AssignSalesperson(salesperson.Id);
        cancelled.Cancel();

        var unattributed = CreateInvoice(9000m);
        unattributed.MarkPosted(Guid.NewGuid());

        var differentPeriod = SalesInvoice.Create(
            id => $"INV-{id:N}", customer.Id, february.Id, new DateOnly(2026, 2, 15), receivable.Id, revenue.Id, 9000m);
        differentPeriod.AssignSalesperson(salesperson.Id);
        differentPeriod.MarkPosted(Guid.NewGuid());

        _fixture.DbContext.Customers.Add(customer);
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.AddRange(january, february);
        _fixture.DbContext.Accounts.AddRange(receivable, revenue);
        _fixture.DbContext.Salespeople.Add(salesperson);
        _fixture.DbContext.SalesInvoices.AddRange(draft, posted, partiallyPaid, paid, voided, cancelled, unattributed, differentPeriod);
        _fixture.DbContext.SaveChanges();

        _salespersonId = salesperson.Id;
        _januaryId = january.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private GetSalespersonPerformanceQueryHandler CreateHandler() => new(_fixture.DbContext);

    [Fact]
    public async Task Handle_RealisticMixOfInvoices_SumsOnlyRevenueRecognizedInvoicesInThePeriod()
    {
        var result = await CreateHandler().Handle(new GetSalespersonPerformanceQuery(_salespersonId, _januaryId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        // Posted (500) + PartiallyPaid (300) + Paid (200) = 1000 -- Draft, Voided, Cancelled,
        // unattributed, and February's invoice are all correctly excluded.
        Assert.Equal(1000m, result.Value.Revenue);
        Assert.Equal(3, result.Value.InvoiceCount);
        Assert.Equal(10m, result.Value.CommissionPercentage);
        Assert.Equal(100m, result.Value.Commission);
    }

    [Fact]
    public async Task Handle_NonExistentSalesperson_Fails()
    {
        var result = await CreateHandler().Handle(new GetSalespersonPerformanceQuery(Guid.NewGuid(), _januaryId), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Salesperson.NotFound", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_PeriodWithNoAttributedRevenue_ReturnsZero()
    {
        var march = FiscalPeriod.Create(
            _fixture.DbContext.FiscalYears.Single().Id, "March", new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 31));
        _fixture.DbContext.FiscalPeriods.Add(march);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new GetSalespersonPerformanceQuery(_salespersonId, march.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(0m, result.Value.Revenue);
        Assert.Equal(0, result.Value.InvoiceCount);
        Assert.Equal(0m, result.Value.Commission);
    }

    public void Dispose() => _fixture.Dispose();
}
