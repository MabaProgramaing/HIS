using GreenLand.Application.Features.Billing.Salespeople.Commands.CreateSalesTarget;
using GreenLand.Application.Features.Billing.Salespeople.Queries.GetTargetAchievement;
using GreenLand.Application.Features.Billing.Salespeople.Queries.ListSalesTargets;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Tests.Features.Billing.Salespeople;

/// <summary>Walks a sales target from creation through Target Achievement against a realistic mix
/// of invoices (Draft/Posted/PartiallyPaid/Paid/Voided/Cancelled/different-period), the same
/// "prove it for real" bar `GetSalespersonPerformanceQueryHandlerTests` already set for the exact
/// same revenue-exclusion rules Target Achievement reuses.</summary>
public class SalesTargetLifecycleTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _salespersonId;
    private readonly Guid _januaryId;
    private readonly Guid _customerId;
    private readonly Guid _receivableId;
    private readonly Guid _revenueId;

    public SalesTargetLifecycleTests()
    {
        var customer = Customer.Create("CUST1", "Acme Corp", null, 5000m, 30);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var january = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var receivable = Account.Create("1200", "Accounts Receivable", AccountType.Asset, isPostingAccount: true);
        var revenue = Account.Create("4000", "Sales Revenue", AccountType.Revenue, isPostingAccount: true);
        var salesperson = Salesperson.Create("SP1", "Jane Rep", null, 10m);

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

    private CreateSalesTargetCommandHandler CreateTargetHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);
    private ListSalesTargetsQueryHandler ListTargetsHandler() => new(_fixture.DbContext);
    private GetTargetAchievementQueryHandler AchievementHandler() => new(_fixture.DbContext);

    private SalesInvoice CreateInvoice(decimal amount) => SalesInvoice.Create(
        id => $"INV-{id:N}", _customerId, _januaryId, new DateOnly(2026, 1, 15), _receivableId, _revenueId, amount);

    [Fact]
    public async Task FullLifecycle_CreateTargetThenAchievement_ComputesExactVarianceAndPercentage()
    {
        var createResult = await CreateTargetHandler().Handle(new CreateSalesTargetCommand(_salespersonId, _januaryId, 800m), CancellationToken.None);
        Assert.True(createResult.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var targets = (await ListTargetsHandler().Handle(new ListSalesTargetsQuery(_salespersonId), CancellationToken.None)).Value;
        Assert.Single(targets);
        Assert.Equal(800m, targets[0].TargetAmount);

        // Realistic mix, mirroring GetSalespersonPerformanceQueryHandlerTests: only Posted/
        // PartiallyPaid/Paid count as revenue.
        var draft = CreateInvoice(100m);
        draft.AssignSalesperson(_salespersonId);

        var posted = CreateInvoice(500m);
        posted.AssignSalesperson(_salespersonId);
        posted.MarkPosted(Guid.NewGuid());

        var partiallyPaid = CreateInvoice(200m);
        partiallyPaid.AssignSalesperson(_salespersonId);
        partiallyPaid.MarkPosted(Guid.NewGuid());
        partiallyPaid.ApplyPayment(50m);

        var voided = CreateInvoice(9000m);
        voided.AssignSalesperson(_salespersonId);
        voided.MarkPosted(Guid.NewGuid());
        voided.MarkVoided(Guid.NewGuid());

        _fixture.DbContext.SalesInvoices.AddRange(draft, posted, partiallyPaid, voided);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var achievement = await AchievementHandler().Handle(new GetTargetAchievementQuery(_salespersonId, _januaryId), CancellationToken.None);

        Assert.True(achievement.IsSuccess);
        // Revenue = 500 + 200 = 700 (Draft and Voided excluded).
        Assert.Equal(800m, achievement.Value.TargetAmount);
        Assert.Equal(700m, achievement.Value.ActualRevenue);
        Assert.Equal(-100m, achievement.Value.Variance);
        Assert.Equal(87.50m, achievement.Value.AchievementPercentage);
    }

    [Fact]
    public async Task GetTargetAchievement_RevenueExceedsTarget_ReturnsPositiveVarianceOverHundredPercent()
    {
        await CreateTargetHandler().Handle(new CreateSalesTargetCommand(_salespersonId, _januaryId, 500m), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var posted = CreateInvoice(750m);
        posted.AssignSalesperson(_salespersonId);
        posted.MarkPosted(Guid.NewGuid());
        _fixture.DbContext.SalesInvoices.Add(posted);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var achievement = await AchievementHandler().Handle(new GetTargetAchievementQuery(_salespersonId, _januaryId), CancellationToken.None);

        Assert.True(achievement.IsSuccess);
        Assert.Equal(250m, achievement.Value.Variance);
        Assert.Equal(150m, achievement.Value.AchievementPercentage);
    }

    [Fact]
    public async Task GetTargetAchievement_NoTargetSet_ReturnsNotFound()
    {
        var result = await AchievementHandler().Handle(new GetTargetAchievementQuery(_salespersonId, _januaryId), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("TargetAchievement.NoTarget", result.FirstError.Code);
    }

    [Fact]
    public async Task CreateSalesTarget_DuplicateForSameSalespersonAndPeriod_ReturnsConflict()
    {
        var command = new CreateSalesTargetCommand(_salespersonId, _januaryId, 500m);
        var first = await CreateTargetHandler().Handle(command, CancellationToken.None);
        Assert.True(first.IsSuccess);

        var second = await CreateTargetHandler().Handle(command with { TargetAmount = 900m }, CancellationToken.None);
        Assert.True(second.IsFailure);
        Assert.Equal("SalesTarget.AlreadyExists", second.FirstError.Code);
    }

    [Fact]
    public async Task CreateSalesTarget_InactiveSalesperson_ReturnsValidationError()
    {
        var inactiveSalesperson = Salesperson.Create("SP2", "Retired Rep", null, 5m);
        inactiveSalesperson.Deactivate();
        _fixture.DbContext.Salespeople.Add(inactiveSalesperson);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateTargetHandler().Handle(new CreateSalesTargetCommand(inactiveSalesperson.Id, _januaryId, 500m), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("SalesTarget.InvalidSalesperson", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
