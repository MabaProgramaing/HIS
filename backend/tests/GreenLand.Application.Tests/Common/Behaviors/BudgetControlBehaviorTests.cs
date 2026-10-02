using GreenLand.Application.Common.Behaviors;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.JournalEntries.Commands.PostJournalEntry;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using MediatR;

namespace GreenLand.Application.Tests.Common.Behaviors;

/// <summary>
/// <see cref="BudgetControlBehavior{TRequest,TResponse}"/> is the sole enforcement point for spec §54
/// Budget Control -- a bug here either silently lets every posting through unchecked (Budget Control never
/// fires at all) or blocks postings that are genuinely within budget (a false positive that would stop the
/// books cold), so both directions are exercised for real against a genuine fiscal-year-to-date budget/
/// actual picture built from real posted <see cref="JournalEntry"/> history, not a mocked query result.
/// Every short-circuit case proves the inner <c>next()</c> delegate was never invoked, the same bar
/// <c>AuthorizationBehaviorTests</c> already set for this codebase's other pipeline behaviors.
/// </summary>
public sealed class BudgetControlBehaviorTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _januaryId;
    private readonly Guid _expenseAccountId;
    private readonly Guid _cashAccountId;

    private sealed record PlainCommand : IRequest<Result>;

    public BudgetControlBehaviorTests()
    {
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var january = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var expense = Account.Create("5000", "Office Supplies", AccountType.Expense, isPostingAccount: true);
        var cash = Account.Create("1010", "Cash", AccountType.Asset, isPostingAccount: true);

        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(january);
        _fixture.DbContext.Accounts.AddRange(expense, cash);
        _fixture.DbContext.SaveChanges();

        _januaryId = january.Id;
        _expenseAccountId = expense.Id;
        _cashAccountId = cash.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private BudgetControlBehavior<PostJournalEntryCommand, Result> CreateBehavior() => new(_fixture.DbContext);

    private Guid CreatePendingEntry(decimal amount)
    {
        var entry = JournalEntry.Create(id => $"JE-{id:N}", _januaryId, new DateOnly(2026, 1, 15));
        entry.AddLine(JournalEntryLine.Create(_expenseAccountId, amount, 0m, "USD", 1m, amount, 0m));
        entry.AddLine(JournalEntryLine.Create(_cashAccountId, 0m, amount, "USD", 1m, 0m, amount));
        entry.SubmitForApproval();
        entry.Approve();

        _fixture.DbContext.JournalEntries.Add(entry);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        return entry.Id;
    }

    private void PostRealEntry(decimal amount)
    {
        var entry = JournalEntry.Create(id => $"JE-{id:N}", _januaryId, new DateOnly(2026, 1, 5));
        entry.AddLine(JournalEntryLine.Create(_expenseAccountId, amount, 0m, "USD", 1m, amount, 0m));
        entry.AddLine(JournalEntryLine.Create(_cashAccountId, 0m, amount, "USD", 1m, 0m, amount));
        entry.SubmitForApproval();
        entry.Approve();
        entry.Post(DateTimeOffset.UtcNow);

        _fixture.DbContext.JournalEntries.Add(entry);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private void CreateBudgetLine(decimal budgetedAmount)
    {
        var budget = Budget.Create("OPEX-2026", "Operating Expenses 2026", _fixture.DbContext.FiscalPeriods.First(p => p.Id == _januaryId).FiscalYearId);
        budget.AddLine(_expenseAccountId, null, _januaryId, budgetedAmount);

        _fixture.DbContext.Budgets.Add(budget);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private static (RequestHandlerDelegate<Result> Next, Func<bool> WasInvoked) SpyNext(Result response)
    {
        var invoked = false;

        Task<Result> Next(CancellationToken ct)
        {
            invoked = true;
            return Task.FromResult(response);
        }

        return (Next, () => invoked);
    }

    [Fact]
    public async Task Handle_RequestNotImplementingIBudgetControlledCommand_AlwaysPassesThrough()
    {
        var behavior = new BudgetControlBehavior<PlainCommand, Result>(_fixture.DbContext);
        var expected = Result.Success();
        var (next, wasInvoked) = SpyNext(expected);

        var result = await behavior.Handle(new PlainCommand(), next, CancellationToken.None);

        Assert.True(wasInvoked());
        Assert.Same(expected, result);
    }

    [Fact]
    public async Task Handle_JournalEntryNotFound_PassesThrough()
    {
        var behavior = CreateBehavior();
        var (next, wasInvoked) = SpyNext(Result.Success());

        var result = await behavior.Handle(new PostJournalEntryCommand(Guid.NewGuid()), next, CancellationToken.None);

        Assert.True(wasInvoked());
        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task Handle_AccountWithNoBudgetLine_PassesThroughUnchecked()
    {
        var entryId = CreatePendingEntry(1_000_000m);
        var behavior = CreateBehavior();
        var (next, wasInvoked) = SpyNext(Result.Success());

        var result = await behavior.Handle(new PostJournalEntryCommand(entryId), next, CancellationToken.None);

        Assert.True(wasInvoked());
        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task Handle_WithinBudget_PassesThrough()
    {
        CreateBudgetLine(1000m);
        var entryId = CreatePendingEntry(400m);
        var behavior = CreateBehavior();
        var expected = Result.Success();
        var (next, wasInvoked) = SpyNext(expected);

        var result = await behavior.Handle(new PostJournalEntryCommand(entryId), next, CancellationToken.None);

        Assert.True(wasInvoked());
        Assert.Same(expected, result);
    }

    [Fact]
    public async Task Handle_ExceedsBudgetOnItsOwn_ReturnsBudgetExceededAndNeverInvokesNext()
    {
        CreateBudgetLine(1000m);
        var entryId = CreatePendingEntry(1200m);
        var behavior = CreateBehavior();
        var (next, wasInvoked) = SpyNext(Result.Success());

        var result = await behavior.Handle(new PostJournalEntryCommand(entryId), next, CancellationToken.None);

        Assert.False(wasInvoked());
        Assert.True(result.IsFailure);
        Assert.Equal("JournalEntry.BudgetExceeded", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_CombinedWithAlreadyPostedActivity_ExceedsBudget_Blocks()
    {
        // Neither the already-posted 700 nor this pending entry's own 400 exceeds the 1000 budget on
        // its own -- only their sum (1100) does. Proves the check is genuinely cumulative
        // fiscal-year-to-date, not just a per-entry comparison against the budgeted amount.
        CreateBudgetLine(1000m);
        PostRealEntry(700m);
        var entryId = CreatePendingEntry(400m);
        var behavior = CreateBehavior();
        var (next, wasInvoked) = SpyNext(Result.Success());

        var result = await behavior.Handle(new PostJournalEntryCommand(entryId), next, CancellationToken.None);

        Assert.False(wasInvoked());
        Assert.Equal("JournalEntry.BudgetExceeded", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_CombinedWithAlreadyPostedActivity_StillWithinBudget_PassesThrough()
    {
        CreateBudgetLine(1000m);
        PostRealEntry(500m);
        var entryId = CreatePendingEntry(400m);
        var behavior = CreateBehavior();
        var (next, wasInvoked) = SpyNext(Result.Success());

        var result = await behavior.Handle(new PostJournalEntryCommand(entryId), next, CancellationToken.None);

        Assert.True(wasInvoked());
        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task Handle_ExactlyAtBudget_PassesThrough()
    {
        // Budget Control only blocks when the projected total would exceed the budget, not merely
        // reach it -- landing exactly on the budgeted amount is still within budget.
        CreateBudgetLine(1000m);
        var entryId = CreatePendingEntry(1000m);
        var behavior = CreateBehavior();
        var (next, wasInvoked) = SpyNext(Result.Success());

        var result = await behavior.Handle(new PostJournalEntryCommand(entryId), next, CancellationToken.None);

        Assert.True(wasInvoked());
        Assert.True(result.IsSuccess);
    }

    /// <summary>Department represents the other two spec §51 scopes added alongside Cost Center
    /// (Branch, Project) -- same grouping-key mechanism in <c>BudgetControlCheck</c>, so this one
    /// case is coverage of the mechanism itself, not a business scenario worth repeating three times.</summary>
    [Fact]
    public async Task Handle_DepartmentScopedBudget_OnlyControlsEntriesTaggedWithThatDepartment()
    {
        var department = Department.Create("SUPPORT", "Support");
        _fixture.DbContext.Departments.Add(department);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var budget = Budget.Create("DEPT-OPEX-2026", "Support Department Expenses 2026", _fixture.DbContext.FiscalPeriods.First(p => p.Id == _januaryId).FiscalYearId);
        budget.AddLine(_expenseAccountId, null, _januaryId, 1000m, departmentId: department.Id);
        _fixture.DbContext.Budgets.Add(budget);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        // Untagged spend is a different (unbudgeted) key entirely -- passes through however large.
        var untaggedEntry = JournalEntry.Create(id => $"JE-{id:N}", _januaryId, new DateOnly(2026, 1, 15));
        untaggedEntry.AddLine(JournalEntryLine.Create(_expenseAccountId, 5000m, 0m, "USD", 1m, 5000m, 0m));
        untaggedEntry.AddLine(JournalEntryLine.Create(_cashAccountId, 0m, 5000m, "USD", 1m, 0m, 5000m));
        untaggedEntry.SubmitForApproval();
        untaggedEntry.Approve();
        _fixture.DbContext.JournalEntries.Add(untaggedEntry);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var untaggedResult = await CreateBehavior().Handle(new PostJournalEntryCommand(untaggedEntry.Id), SpyNext(Result.Success()).Next, CancellationToken.None);
        Assert.True(untaggedResult.IsSuccess);

        // Tagged with the same department, over the 1000 budgeted -- blocked.
        var taggedEntry = JournalEntry.Create(id => $"JE-{id:N}", _januaryId, new DateOnly(2026, 1, 16));
        taggedEntry.AddLine(JournalEntryLine.Create(_expenseAccountId, 1200m, 0m, "USD", 1m, 1200m, 0m, departmentId: department.Id));
        taggedEntry.AddLine(JournalEntryLine.Create(_cashAccountId, 0m, 1200m, "USD", 1m, 0m, 1200m));
        taggedEntry.SubmitForApproval();
        taggedEntry.Approve();
        _fixture.DbContext.JournalEntries.Add(taggedEntry);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var taggedResult = await CreateBehavior().Handle(new PostJournalEntryCommand(taggedEntry.Id), SpyNext(Result.Success()).Next, CancellationToken.None);
        Assert.True(taggedResult.IsFailure);
        Assert.Equal("JournalEntry.BudgetExceeded", taggedResult.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
