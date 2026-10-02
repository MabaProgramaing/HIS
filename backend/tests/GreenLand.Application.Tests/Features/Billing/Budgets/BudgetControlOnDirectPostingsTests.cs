using GreenLand.Application.Features.Billing.Accruals.Commands.CreateAccrual;
using GreenLand.Application.Features.Billing.BankTransactions.Commands.RecordBankWithdrawal;
using GreenLand.Application.Features.Billing.Cheques.Commands.IssueOutgoingCheque;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.Budgets;

/// <summary>
/// Spec §54 Budget Control gates the decisions that commit money -- posting a purchase invoice and issuing an outgoing
/// cheque -- not the recording of something that has already happened. Refusing to record a bank withdrawal or an
/// accrual would not stop the spending, it would make the books wrong, so those must still go through over budget.
/// </summary>
public class BudgetControlOnDirectPostingsTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _yearId;
    private readonly Guid _periodId;
    private readonly Guid _bankAccountId;
    private readonly Guid _budgetedExpenseId;
    private readonly Guid _freeExpenseId;
    private readonly Guid _accruedPayableId;

    public BudgetControlOnDirectPostingsTests()
    {
        var year = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var period = FiscalPeriod.Create(year.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var cash = Account.Create("1010", "Bank -- Main", AccountType.Asset, isPostingAccount: true, isCashAccount: true);
        var budgeted = Account.Create("6100", "Bank Fees", AccountType.Expense, isPostingAccount: true);
        var free = Account.Create("6200", "Miscellaneous", AccountType.Expense, isPostingAccount: true);
        var accrued = Account.Create("2200", "Accrued Expenses Payable", AccountType.Liability, isPostingAccount: true);
        var bankAccount = BankAccount.Create("BNK1", "Main Operating Account", "First National", "0011", cash.Id);

        _fixture.DbContext.Currencies.Add(Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true));
        _fixture.DbContext.FiscalYears.Add(year);
        _fixture.DbContext.FiscalPeriods.Add(period);
        _fixture.DbContext.Accounts.AddRange(cash, budgeted, free, accrued);
        _fixture.DbContext.BankAccounts.Add(bankAccount);

        var budget = Budget.Create("OPEX-2026", "Operating", year.Id);
        budget.AddLine(budgeted.Id, null, period.Id, 100m);
        _fixture.DbContext.Budgets.Add(budget);
        _fixture.DbContext.SaveChanges();

        _yearId = year.Id;
        _periodId = period.Id;
        _bankAccountId = bankAccount.Id;
        _budgetedExpenseId = budgeted.Id;
        _freeExpenseId = free.Id;
        _accruedPayableId = accrued.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    public void Dispose() => _fixture.Dispose();

    private Task<GreenLand.Application.Common.Models.Result<Guid>> Withdraw(Guid expenseId, decimal amount) =>
        new RecordBankWithdrawalCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider()).Handle(
            new RecordBankWithdrawalCommand(_bankAccountId, _periodId, new DateOnly(2026, 1, 15), amount, expenseId, "fee", null), CancellationToken.None);

    private Task<GreenLand.Application.Common.Models.Result<Guid>> Cheque(string number, Guid expenseId, decimal amount) =>
        new IssueOutgoingChequeCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider()).Handle(
            new IssueOutgoingChequeCommand(number, _bankAccountId, "Acme", amount, new DateOnly(2026, 1, 15), null, _periodId, expenseId, null),
            CancellationToken.None);

    private Task<GreenLand.Application.Common.Models.Result<Guid>> Accrue(Guid expenseId, decimal amount) =>
        new CreateAccrualCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider()).Handle(
            new CreateAccrualCommand(AccrualType.ExpenseAccrual, _accruedPayableId, expenseId, amount, _periodId, new DateOnly(2026, 1, 31), "accrued"),
            CancellationToken.None);

    [Fact]
    public async Task AnOutgoingChequeOverTheBudget_IsRefused_NoChequeIssued()
    {
        var result = await Cheque("2001", _budgetedExpenseId, 150m);

        Assert.Equal("JournalEntry.BudgetExceeded", result.FirstError.Code);
        Assert.Empty(_fixture.DbContext.Cheques);
        Assert.Empty(_fixture.DbContext.JournalEntries);
    }

    /// <summary>The budget is year to date across every route: what an invoice or an earlier cheque spent counts against the next.</summary>
    [Fact]
    public async Task SpendAlreadyPosted_CountsAgainstAChequeTheBudget()
    {
        Assert.True((await Cheque("2002", _budgetedExpenseId, 60m)).IsSuccess);

        var second = await Cheque("2003", _budgetedExpenseId, 50m);
        Assert.Equal("JournalEntry.BudgetExceeded", second.FirstError.Code);

        Assert.True((await Cheque("2004", _budgetedExpenseId, 40m)).IsSuccess);
    }

    [Fact]
    public async Task AChequeWithinBudget_OrOnAnUnbudgetedAccount_IsUntouched()
    {
        Assert.True((await Cheque("2005", _budgetedExpenseId, 100m)).IsSuccess);
        Assert.True((await Cheque("2006", _freeExpenseId, 5_000m)).IsSuccess);
    }

    /// <summary>What has already happened must still be recorded, over budget or not, or the books stop matching the bank.</summary>
    [Fact]
    public async Task AWithdrawalAndAnAccrual_AreStillRecorded_EvenOverTheBudget()
    {
        Assert.True((await Withdraw(_budgetedExpenseId, 500m)).IsSuccess);
        Assert.True((await Accrue(_budgetedExpenseId, 500m)).IsSuccess);
    }
}
