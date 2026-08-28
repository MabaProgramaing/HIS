using GreenLand.Application.Features.Billing.PettyCash.Commands.FundPettyCash;
using GreenLand.Application.Features.Billing.PettyCash.Commands.RecordPettyCashExpense;
using GreenLand.Application.Features.Billing.PettyCash.Commands.ReplenishPettyCashFund;
using GreenLand.Application.Features.Billing.PettyCash.Commands.SettlePettyCashFund;
using GreenLand.Application.Features.Billing.PettyCash.Queries.GetPettyCashFundBalance;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.PettyCash;

/// <summary>Walks the full imprest cycle through the real command handlers -- Fund, two Expenses,
/// Replenish, a third Expense, a blocked Settle, a second Replenish, and a final Settle -- checking
/// the derived balance and the GL postings at each step, the same "prove the arithmetic for real"
/// bar this session's other reconciliation-shaped slices set.</summary>
public class PettyCashLifecycleTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _fiscalPeriodId;
    private readonly Guid _fundId;
    private readonly Guid _bankAccountId;
    private readonly Guid _officeSuppliesId;
    private readonly Guid _travelId;

    public PettyCashLifecycleTests()
    {
        var currency = Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var january = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var bank = Account.Create("1010", "Bank", AccountType.Asset, isPostingAccount: true, isCashAccount: true);
        var pettyCash = Account.Create("1050", "Petty Cash", AccountType.Asset, isPostingAccount: true, isCashAccount: true);
        var officeSupplies = Account.Create("6000", "Office Supplies Expense", AccountType.Expense, isPostingAccount: true);
        var travel = Account.Create("6010", "Travel Expense", AccountType.Expense, isPostingAccount: true);
        var fund = PettyCashFund.Create("PCF1", "Front Desk Fund", "Jane Doe", pettyCash.Id, 500m);

        _fixture.DbContext.Currencies.Add(currency);
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(january);
        _fixture.DbContext.Accounts.AddRange(bank, pettyCash, officeSupplies, travel);
        _fixture.DbContext.PettyCashFunds.Add(fund);
        _fixture.DbContext.SaveChanges();

        _fiscalPeriodId = january.Id;
        _fundId = fund.Id;
        _bankAccountId = bank.Id;
        _officeSuppliesId = officeSupplies.Id;
        _travelId = travel.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private FundPettyCashCommandHandler FundHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());
    private RecordPettyCashExpenseCommandHandler ExpenseHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());
    private ReplenishPettyCashFundCommandHandler ReplenishHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());
    private SettlePettyCashFundCommandHandler SettleHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());
    private GetPettyCashFundBalanceQueryHandler BalanceHandler() => new(_fixture.DbContext);

    private async Task<decimal> BalanceAsync() =>
        (await BalanceHandler().Handle(new GetPettyCashFundBalanceQuery(_fundId), CancellationToken.None)).Value;

    [Fact]
    public async Task FullImprestCycle_FundExpenseReplenishSettle_TracksBalanceAndPostsCorrectly()
    {
        // 1. Fund the float: Dr Petty Cash 500, Cr Bank 500.
        var fundingResult = await FundHandler().Handle(
            new FundPettyCashCommand(_fundId, _fiscalPeriodId, new DateOnly(2026, 1, 2), 500m, _bankAccountId, null), CancellationToken.None);
        Assert.True(fundingResult.IsSuccess);
        Assert.Equal(500m, await BalanceAsync());

        // 2. Two vouchers, no GL postings yet.
        var expense1 = await ExpenseHandler().Handle(
            new RecordPettyCashExpenseCommand(_fundId, new DateOnly(2026, 1, 5), 30m, _officeSuppliesId, "Paper"), CancellationToken.None);
        var expense2 = await ExpenseHandler().Handle(
            new RecordPettyCashExpenseCommand(_fundId, new DateOnly(2026, 1, 6), 45m, _travelId, "Taxi"), CancellationToken.None);
        Assert.True(expense1.IsSuccess);
        Assert.True(expense2.IsSuccess);
        Assert.Equal(425m, await BalanceAsync());
        Assert.Equal(1, await _fixture.DbContext.JournalEntries.CountAsync()); // still just the Funding entry -- expenses post nothing yet.

        // 3. Replenish: one JE line per distinct expense account, Cr Bank for the total.
        var replenishResult = await ReplenishHandler().Handle(
            new ReplenishPettyCashFundCommand(_fundId, _fiscalPeriodId, new DateOnly(2026, 1, 10), _bankAccountId, null), CancellationToken.None);
        Assert.True(replenishResult.IsSuccess);
        Assert.Equal(500m, await BalanceAsync());

        var replenishmentEntry = await _fixture.DbContext.JournalEntries.Include(e => e.Lines)
            .SingleAsync(e => e.SourceType == "PettyCashReplenishment");
        Assert.Equal(3, replenishmentEntry.Lines.Count);
        Assert.Equal(30m, replenishmentEntry.Lines.Single(l => l.AccountId == _officeSuppliesId).DebitAmount);
        Assert.Equal(45m, replenishmentEntry.Lines.Single(l => l.AccountId == _travelId).DebitAmount);
        Assert.Equal(75m, replenishmentEntry.Lines.Single(l => l.AccountId == _bankAccountId).CreditAmount);

        var reimbursedExpense1 = await _fixture.DbContext.PettyCashTransactions.FirstAsync(t => t.Id == expense1.Value);
        Assert.NotNull(reimbursedExpense1.ReplenishmentTransactionId);

        // 4. Nothing left to replenish.
        var emptyReplenish = await ReplenishHandler().Handle(
            new ReplenishPettyCashFundCommand(_fundId, _fiscalPeriodId, new DateOnly(2026, 1, 11), _bankAccountId, null), CancellationToken.None);
        Assert.True(emptyReplenish.IsFailure);
        Assert.Equal("PettyCashReplenishment.NothingOutstanding", emptyReplenish.FirstError.Code);

        // 5. A third voucher leaves the fund with an outstanding expense again.
        await ExpenseHandler().Handle(new RecordPettyCashExpenseCommand(_fundId, new DateOnly(2026, 1, 15), 20m, _travelId, "Parking"), CancellationToken.None);
        Assert.Equal(480m, await BalanceAsync());

        // 6. Settling with an outstanding voucher is blocked.
        var blockedSettle = await SettleHandler().Handle(
            new SettlePettyCashFundCommand(_fundId, _fiscalPeriodId, new DateOnly(2026, 1, 20), _bankAccountId, null), CancellationToken.None);
        Assert.True(blockedSettle.IsFailure);
        Assert.Equal("PettyCashSettlement.OutstandingExpenses", blockedSettle.FirstError.Code);

        // 7. Replenish the last voucher, back to the full float.
        await ReplenishHandler().Handle(
            new ReplenishPettyCashFundCommand(_fundId, _fiscalPeriodId, new DateOnly(2026, 1, 20), _bankAccountId, null), CancellationToken.None);
        Assert.Equal(500m, await BalanceAsync());

        // 8. Settle: the full 500 returns to the bank, and the fund is deactivated.
        var settleResult = await SettleHandler().Handle(
            new SettlePettyCashFundCommand(_fundId, _fiscalPeriodId, new DateOnly(2026, 1, 25), _bankAccountId, null), CancellationToken.None);
        Assert.True(settleResult.IsSuccess);
        Assert.NotNull(settleResult.Value);
        Assert.Equal(0m, await BalanceAsync());

        var fund = await _fixture.DbContext.PettyCashFunds.FirstAsync(f => f.Id == _fundId);
        Assert.False(fund.IsActive);

        var settlementEntry = await _fixture.DbContext.JournalEntries.Include(e => e.Lines).SingleAsync(e => e.SourceType == "PettyCashSettlement");
        Assert.Equal(500m, settlementEntry.Lines.Single(l => l.AccountId == _bankAccountId).DebitAmount);
    }

    [Fact]
    public async Task SettlePettyCashFund_ZeroBalanceFund_DeactivatesWithoutPostingAnEntry()
    {
        var settleResult = await SettleHandler().Handle(
            new SettlePettyCashFundCommand(_fundId, _fiscalPeriodId, new DateOnly(2026, 1, 3), _bankAccountId, null), CancellationToken.None);

        Assert.True(settleResult.IsSuccess);
        Assert.Null(settleResult.Value);
        Assert.Equal(0, await _fixture.DbContext.JournalEntries.CountAsync());

        var fund = await _fixture.DbContext.PettyCashFunds.FirstAsync(f => f.Id == _fundId);
        Assert.False(fund.IsActive);
    }

    public void Dispose() => _fixture.Dispose();
}
