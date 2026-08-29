using GreenLand.Application.Features.Billing.Salespeople.Commands.CreateCommissionRule;
using GreenLand.Application.Features.Billing.Salespeople.Queries.GetSalespersonPerformance;
using GreenLand.Application.Features.Billing.Salespeople.Queries.ListCommissionRules;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Tests.Features.Billing.Salespeople;

/// <summary>Proves the "highest qualifying tier wins" commission resolution for real -- a
/// salesperson with two rules (5% from 0, 8% from 1000) whose actual revenue lands above the
/// higher threshold should be charged the higher rate on the whole revenue figure, not a marginal/
/// graduated blend -- and that a salesperson with no rules at all keeps their own flat rate
/// unchanged (already proven by the pre-existing, untouched sibling
/// <c>GetSalespersonPerformanceQueryHandlerTests</c>).</summary>
public class CommissionRuleLifecycleTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _salespersonId;
    private readonly Guid _januaryId;
    private readonly Guid _customerId;
    private readonly Guid _receivableId;
    private readonly Guid _revenueId;

    public CommissionRuleLifecycleTests()
    {
        var customer = Customer.Create("CUST1", "Acme Corp", null, 50000m, 30);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var january = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var receivable = Account.Create("1200", "Accounts Receivable", AccountType.Asset, isPostingAccount: true);
        var revenue = Account.Create("4000", "Sales Revenue", AccountType.Revenue, isPostingAccount: true);
        var salesperson = Salesperson.Create("SP1", "Jane Rep", null, 3m);

        _fixture.DbContext.Customers.Add(customer);
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(january);
        _fixture.DbContext.Accounts.AddRange(receivable, revenue);
        _fixture.DbContext.Salespeople.Add(salesperson);
        _fixture.DbContext.SaveChanges();

        _salespersonId = salesperson.Id;
        _januaryId = january.Id;
        _customerId = customer.Id;
        _receivableId = receivable.Id;
        _revenueId = revenue.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private CreateCommissionRuleCommandHandler CreateRuleHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);
    private ListCommissionRulesQueryHandler ListRulesHandler() => new(_fixture.DbContext);
    private GetSalespersonPerformanceQueryHandler PerformanceHandler() => new(_fixture.DbContext);

    private void PostInvoice(decimal amount)
    {
        var invoice = SalesInvoice.Create(id => $"INV-{id:N}", _customerId, _januaryId, new DateOnly(2026, 1, 15), _receivableId, _revenueId, amount);
        invoice.AssignSalesperson(_salespersonId);
        invoice.MarkPosted(Guid.NewGuid());
        _fixture.DbContext.SalesInvoices.Add(invoice);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Performance_RevenueAboveHigherTier_UsesHighestQualifyingRateOnWholeRevenue()
    {
        var lowTier = await CreateRuleHandler().Handle(new CreateCommissionRuleCommand(_salespersonId, 0m, 5m), CancellationToken.None);
        Assert.True(lowTier.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var highTier = await CreateRuleHandler().Handle(new CreateCommissionRuleCommand(_salespersonId, 1000m, 8m), CancellationToken.None);
        Assert.True(highTier.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var rules = (await ListRulesHandler().Handle(new ListCommissionRulesQuery(_salespersonId), CancellationToken.None)).Value;
        Assert.Equal(2, rules.Count);
        Assert.Equal(0m, rules[0].MinimumRevenue); // ordered lowest threshold first
        Assert.Equal(1000m, rules[1].MinimumRevenue);

        PostInvoice(1500m);

        var performance = await PerformanceHandler().Handle(new GetSalespersonPerformanceQuery(_salespersonId, _januaryId), CancellationToken.None);

        Assert.True(performance.IsSuccess);
        Assert.Equal(1500m, performance.Value.Revenue);
        Assert.Equal(8m, performance.Value.CommissionPercentage); // the higher tier, not the salesperson's own flat 3%
        Assert.Equal(120m, performance.Value.Commission); // 1500 * 8% -- the whole revenue, not a marginal blend
    }

    [Fact]
    public async Task Performance_RevenueBelowLowestTierThreshold_FallsBackToFlatRate()
    {
        await CreateRuleHandler().Handle(new CreateCommissionRuleCommand(_salespersonId, 1000m, 8m), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        PostInvoice(500m);

        var performance = await PerformanceHandler().Handle(new GetSalespersonPerformanceQuery(_salespersonId, _januaryId), CancellationToken.None);

        Assert.True(performance.IsSuccess);
        Assert.Equal(3m, performance.Value.CommissionPercentage); // no rule qualifies at 500 revenue -- falls back to the flat 3%.
        Assert.Equal(15m, performance.Value.Commission);
    }

    [Fact]
    public async Task CreateCommissionRule_DuplicateThresholdForSameSalesperson_ReturnsConflict()
    {
        var command = new CreateCommissionRuleCommand(_salespersonId, 1000m, 8m);
        var first = await CreateRuleHandler().Handle(command, CancellationToken.None);
        Assert.True(first.IsSuccess);

        var second = await CreateRuleHandler().Handle(command with { CommissionPercentage = 9m }, CancellationToken.None);
        Assert.True(second.IsFailure);
        Assert.Equal("CommissionRule.AlreadyExists", second.FirstError.Code);
    }

    [Fact]
    public async Task CreateCommissionRule_InactiveSalesperson_ReturnsValidationError()
    {
        var inactiveSalesperson = Salesperson.Create("SP2", "Retired Rep", null, 5m);
        inactiveSalesperson.Deactivate();
        _fixture.DbContext.Salespeople.Add(inactiveSalesperson);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateRuleHandler().Handle(new CreateCommissionRuleCommand(inactiveSalesperson.Id, 1000m, 8m), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("CommissionRule.InvalidSalesperson", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
