using GreenLand.Application.Features.Billing.Budgets.Commands.AddBudgetLine;
using GreenLand.Application.Features.Billing.Budgets.Commands.CreateBudget;
using GreenLand.Application.Features.Billing.Budgets.Queries.GetBudgetVsActual;
using GreenLand.Application.Features.Billing.Budgets.Queries.ListBudgetLines;
using GreenLand.Application.Features.Billing.Budgets.Queries.ListBudgets;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.Budgets;

/// <summary>Walks a real budget from creation through adding cumulative monthly lines to a live
/// Budget vs Actual comparison against real posted Journal Entries, proving the exact
/// budgeted-to-date/actual-to-date/variance arithmetic -- the same "prove the arithmetic for real"
/// bar this session's other ledger-shaped slices set.</summary>
public class BudgetLifecycleTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _fiscalYearId;
    private readonly Guid _januaryId;
    private readonly Guid _februaryId;
    private readonly Guid _itExpenseId;
    private readonly Guid _bankId;
    private readonly Guid _itCostCenterId;

    public BudgetLifecycleTests()
    {
        var currency = Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var january = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var february = FiscalPeriod.Create(fiscalYear.Id, "February", new DateOnly(2026, 2, 1), new DateOnly(2026, 2, 28));
        var itExpense = Account.Create("6100", "IT Expense", AccountType.Expense, isPostingAccount: true);
        var bank = Account.Create("1010", "Bank", AccountType.Asset, isPostingAccount: true);
        var itCostCenter = CostCenter.Create("IT", "Information Technology");

        _fixture.DbContext.Currencies.Add(currency);
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.AddRange(january, february);
        _fixture.DbContext.Accounts.AddRange(itExpense, bank);
        _fixture.DbContext.BillingCostCenters.Add(itCostCenter);
        _fixture.DbContext.SaveChanges();

        _fiscalYearId = fiscalYear.Id;
        _januaryId = january.Id;
        _februaryId = february.Id;
        _itExpenseId = itExpense.Id;
        _bankId = bank.Id;
        _itCostCenterId = itCostCenter.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private CreateBudgetCommandHandler CreateBudgetHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);
    private AddBudgetLineCommandHandler AddLineHandler() => new(_fixture.DbContext, _fixture.UnitOfWork);
    private ListBudgetsQueryHandler ListBudgetsHandler() => new(_fixture.DbContext);
    private ListBudgetLinesQueryHandler ListLinesHandler() => new(_fixture.DbContext);
    private GetBudgetVsActualQueryHandler VsActualHandler() => new(_fixture.DbContext);

    private void PostExpense(Guid fiscalPeriodId, DateOnly date, decimal amount, Guid? costCenterId = null)
    {
        var entry = JournalEntry.Create(id => $"JE-{id:N}", fiscalPeriodId, date);
        entry.AddLine(JournalEntryLine.Create(_itExpenseId, amount, 0m, "USD", 1m, amount, 0m, costCenterId: costCenterId));
        entry.AddLine(JournalEntryLine.Create(_bankId, 0m, amount, "USD", 1m, 0m, amount));
        entry.SubmitForApproval();
        entry.Approve();
        entry.Post(DateTimeOffset.UtcNow);
        _fixture.DbContext.JournalEntries.Add(entry);
        _fixture.DbContext.SaveChanges();
    }

    [Fact]
    public async Task FullLifecycle_CreateBudgetAddLinesCompareToActual_ComputesExactVariance()
    {
        var createResult = await CreateBudgetHandler().Handle(new CreateBudgetCommand("BUD1", "IT Budget 2026", _fiscalYearId), CancellationToken.None);
        Assert.True(createResult.IsSuccess);
        var budgetId = createResult.Value;
        _fixture.DbContext.ChangeTracker.Clear();

        var janLine = await AddLineHandler().Handle(new AddBudgetLineCommand(budgetId, _itExpenseId, null, _januaryId, 5000m), CancellationToken.None);
        Assert.True(janLine.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var febLine = await AddLineHandler().Handle(new AddBudgetLineCommand(budgetId, _itExpenseId, null, _februaryId, 5000m), CancellationToken.None);
        Assert.True(febLine.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var lines = (await ListLinesHandler().Handle(new ListBudgetLinesQuery(budgetId), CancellationToken.None)).Value;
        Assert.Equal(2, lines.Count);

        var budgets = (await ListBudgetsHandler().Handle(new ListBudgetsQuery(), CancellationToken.None)).Value;
        Assert.Single(budgets);
        Assert.Equal("Original", budgets[0].Version);

        // Actual spend: 3000 in January, another 4000 in February -- 7000 cumulative through February.
        PostExpense(_januaryId, new DateOnly(2026, 1, 15), 3000m);
        PostExpense(_februaryId, new DateOnly(2026, 2, 10), 4000m);

        var vsActual = await VsActualHandler().Handle(new GetBudgetVsActualQuery(budgetId, _februaryId), CancellationToken.None);
        Assert.True(vsActual.IsSuccess);
        var line = Assert.Single(vsActual.Value);
        Assert.Equal(_itExpenseId, line.AccountId);
        Assert.Null(line.CostCenterId);
        Assert.Equal(10000m, line.BudgetedAmount); // cumulative Jan (5000) + Feb (5000)
        Assert.Equal(7000m, line.ActualAmount); // cumulative Jan (3000) + Feb (4000)
        Assert.Equal(3000m, line.VarianceAmount); // under budget by 3000
        Assert.Equal(30.00m, line.VariancePercentage);

        // January alone: budgeted 5000, actual 3000, variance 2000 (40%).
        var januaryOnly = await VsActualHandler().Handle(new GetBudgetVsActualQuery(budgetId, _januaryId), CancellationToken.None);
        Assert.True(januaryOnly.IsSuccess);
        var januaryLine = Assert.Single(januaryOnly.Value);
        Assert.Equal(5000m, januaryLine.BudgetedAmount);
        Assert.Equal(3000m, januaryLine.ActualAmount);
        Assert.Equal(2000m, januaryLine.VarianceAmount);
        Assert.Equal(40.00m, januaryLine.VariancePercentage);
    }

    [Fact]
    public async Task AddBudgetLine_SameAccountDifferentCostCenters_BothLinesCoexistAndReportSeparately()
    {
        var budgetId = (await CreateBudgetHandler().Handle(new CreateBudgetCommand("BUD2", "Dept Budget 2026", _fiscalYearId), CancellationToken.None)).Value;
        _fixture.DbContext.ChangeTracker.Clear();

        var noCostCenterLine = await AddLineHandler().Handle(new AddBudgetLineCommand(budgetId, _itExpenseId, null, _januaryId, 1000m), CancellationToken.None);
        Assert.True(noCostCenterLine.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var itCostCenterLine = await AddLineHandler().Handle(new AddBudgetLineCommand(budgetId, _itExpenseId, _itCostCenterId, _januaryId, 2000m), CancellationToken.None);
        Assert.True(itCostCenterLine.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        PostExpense(_januaryId, new DateOnly(2026, 1, 5), 500m, costCenterId: null);
        PostExpense(_januaryId, new DateOnly(2026, 1, 6), 800m, costCenterId: _itCostCenterId);

        var vsActual = (await VsActualHandler().Handle(new GetBudgetVsActualQuery(budgetId, _januaryId), CancellationToken.None)).Value;
        Assert.Equal(2, vsActual.Count);

        var untagged = vsActual.Single(l => l.CostCenterId is null);
        Assert.Equal(1000m, untagged.BudgetedAmount);
        Assert.Equal(500m, untagged.ActualAmount);

        var tagged = vsActual.Single(l => l.CostCenterId == _itCostCenterId);
        Assert.Equal(2000m, tagged.BudgetedAmount);
        Assert.Equal(800m, tagged.ActualAmount);
        Assert.Equal("IT", tagged.CostCenterCode);
    }

    [Fact]
    public async Task AddBudgetLine_DuplicateAccountCostCenterPeriod_ReturnsConflict()
    {
        var budgetId = (await CreateBudgetHandler().Handle(new CreateBudgetCommand("BUD3", "Dup Test", _fiscalYearId), CancellationToken.None)).Value;
        _fixture.DbContext.ChangeTracker.Clear();

        await AddLineHandler().Handle(new AddBudgetLineCommand(budgetId, _itExpenseId, null, _januaryId, 1000m), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var duplicate = await AddLineHandler().Handle(new AddBudgetLineCommand(budgetId, _itExpenseId, null, _januaryId, 2000m), CancellationToken.None);

        Assert.True(duplicate.IsFailure);
        Assert.Equal("BudgetLine.AlreadyExists", duplicate.FirstError.Code);
    }

    [Fact]
    public async Task AddBudgetLine_InactiveAccount_ReturnsValidationError()
    {
        var inactiveAccount = Account.Create("6200", "Retired Expense", AccountType.Expense, isPostingAccount: true);
        inactiveAccount.Deactivate();
        _fixture.DbContext.Accounts.Add(inactiveAccount);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var budgetId = (await CreateBudgetHandler().Handle(new CreateBudgetCommand("BUD4", "Inactive Test", _fiscalYearId), CancellationToken.None)).Value;
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await AddLineHandler().Handle(new AddBudgetLineCommand(budgetId, inactiveAccount.Id, null, _januaryId, 1000m), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("BudgetLine.InvalidAccount", result.FirstError.Code);
    }

    [Fact]
    public async Task AddBudgetLine_FiscalPeriodFromDifferentYear_ReturnsValidationError()
    {
        var otherYear = FiscalYear.Create("FY2027", "Fiscal Year 2027", new DateOnly(2027, 1, 1), new DateOnly(2027, 12, 31));
        var otherPeriod = FiscalPeriod.Create(otherYear.Id, "January 2027", new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 31));
        _fixture.DbContext.FiscalYears.Add(otherYear);
        _fixture.DbContext.FiscalPeriods.Add(otherPeriod);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var budgetId = (await CreateBudgetHandler().Handle(new CreateBudgetCommand("BUD5", "Cross Year Test", _fiscalYearId), CancellationToken.None)).Value;
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await AddLineHandler().Handle(new AddBudgetLineCommand(budgetId, _itExpenseId, null, otherPeriod.Id, 1000m), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("BudgetLine.InvalidFiscalPeriod", result.FirstError.Code);
    }

    /// <summary>Department represents the other two spec §51 scopes added alongside Cost Center
    /// (Branch, Project) -- each follows the identical scoped-grouping path in
    /// <c>GetBudgetVsActualQueryHandler</c>/<c>BudgetControlCheck</c>, so one representative case
    /// here is real coverage of the mechanism without three near-identical copies of the Cost
    /// Center test above.</summary>
    [Fact]
    public async Task AddBudgetLine_SameAccountDifferentDepartments_BothLinesCoexistAndReportSeparately()
    {
        var department = Department.Create("SUPPORT", "Support");
        _fixture.DbContext.Departments.Add(department);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var budgetId = (await CreateBudgetHandler().Handle(new CreateBudgetCommand("BUD7", "Dept-Scoped Budget 2026", _fiscalYearId), CancellationToken.None)).Value;
        _fixture.DbContext.ChangeTracker.Clear();

        var noDepartmentLine = await AddLineHandler().Handle(new AddBudgetLineCommand(budgetId, _itExpenseId, null, _januaryId, 1000m), CancellationToken.None);
        Assert.True(noDepartmentLine.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var departmentLine = await AddLineHandler().Handle(
            new AddBudgetLineCommand(budgetId, _itExpenseId, null, _januaryId, 2000m, DepartmentId: department.Id), CancellationToken.None);
        Assert.True(departmentLine.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        PostExpenseWithDepartment(new DateOnly(2026, 1, 5), 500m, departmentId: null);
        PostExpenseWithDepartment(new DateOnly(2026, 1, 6), 800m, departmentId: department.Id);

        var vsActual = (await VsActualHandler().Handle(new GetBudgetVsActualQuery(budgetId, _januaryId), CancellationToken.None)).Value;
        Assert.Equal(2, vsActual.Count);

        var untagged = vsActual.Single(l => l.DepartmentId is null);
        Assert.Equal(1000m, untagged.BudgetedAmount);
        Assert.Equal(500m, untagged.ActualAmount);

        var tagged = vsActual.Single(l => l.DepartmentId == department.Id);
        Assert.Equal(2000m, tagged.BudgetedAmount);
        Assert.Equal(800m, tagged.ActualAmount);
        Assert.Equal("SUPPORT", tagged.DepartmentCode);
    }

    private void PostExpenseWithDepartment(DateOnly date, decimal amount, Guid? departmentId)
    {
        var entry = JournalEntry.Create(id => $"JE-{id:N}", _januaryId, date);
        entry.AddLine(JournalEntryLine.Create(_itExpenseId, amount, 0m, "USD", 1m, amount, 0m, departmentId: departmentId));
        entry.AddLine(JournalEntryLine.Create(_bankId, 0m, amount, "USD", 1m, 0m, amount));
        entry.SubmitForApproval();
        entry.Approve();
        entry.Post(DateTimeOffset.UtcNow);
        _fixture.DbContext.JournalEntries.Add(entry);
        _fixture.DbContext.SaveChanges();
    }

    [Fact]
    public async Task CreateBudget_DuplicateCode_ReturnsConflict()
    {
        var command = new CreateBudgetCommand("BUD6", "First", _fiscalYearId);
        var first = await CreateBudgetHandler().Handle(command, CancellationToken.None);
        Assert.True(first.IsSuccess);

        var second = await CreateBudgetHandler().Handle(command with { Name = "Second" }, CancellationToken.None);
        Assert.True(second.IsFailure);
        Assert.Equal("Budget.CodeTaken", second.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
