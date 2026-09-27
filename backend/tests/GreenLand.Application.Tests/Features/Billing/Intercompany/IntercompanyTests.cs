using GreenLand.Application.Features.Billing.Intercompany;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.Intercompany;

/// <summary>Transactions between group companies, their reconciliation and the consolidation worksheet (spec §49-50).</summary>
public class IntercompanyTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _periodId;
    private readonly Guid _companyA;
    private readonly Guid _companyB;
    private readonly Guid _dueFrom;
    private readonly Guid _dueTo;
    private readonly Guid _revenue;
    private readonly Guid _expense;
    private readonly Guid _cash;
    private readonly Guid _receivable;

    private static readonly DateOnly Date = new(2026, 1, 15);

    public IntercompanyTests()
    {
        var usd = Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var period = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var a = Company.Create("HOSP", "GreenLand Hospital");
        var b = Company.Create("LAB", "GreenLand Labs");
        var dueFrom = Account.Create("1350", "Intercompany Receivable", AccountType.Asset, isPostingAccount: true);
        var dueTo = Account.Create("2350", "Intercompany Payable", AccountType.Liability, isPostingAccount: true);
        var revenue = Account.Create("4000", "Service Revenue", AccountType.Revenue, isPostingAccount: true);
        var expense = Account.Create("5000", "Services Purchased", AccountType.Expense, isPostingAccount: true);
        var cash = Account.Create("1010", "Bank", AccountType.Asset, isPostingAccount: true);
        var receivable = Account.Create("1200", "Accounts Receivable", AccountType.Asset, isPostingAccount: true);

        _fixture.DbContext.Currencies.Add(usd);
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(period);
        _fixture.DbContext.Companies.AddRange(a, b);
        _fixture.DbContext.Accounts.AddRange(dueFrom, dueTo, revenue, expense, cash, receivable);
        _fixture.DbContext.PostingRules.Add(PostingRule.Create(PostingRuleEvents.IntercompanyTransactionPosted, dueFrom.Id, dueTo.Id, null));
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        (_periodId, _companyA, _companyB) = (period.Id, a.Id, b.Id);
        (_dueFrom, _dueTo, _revenue, _expense, _cash, _receivable) = (dueFrom.Id, dueTo.Id, revenue.Id, expense.Id, cash.Id, receivable.Id);
    }

    public void Dispose() => _fixture.Dispose();

    private async Task<GreenLand.Application.Common.Models.Result<Guid>> CreateAsync(
        IntercompanyTransactionType type, decimal amount, Guid fromAccount, Guid toAccount, Guid? from = null, Guid? to = null)
    {
        var result = await new CreateIntercompanyTransactionCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider())
            .Handle(new CreateIntercompanyTransactionCommand(type, from ?? _companyA, to ?? _companyB, Date, _periodId, amount, fromAccount, toAccount), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();
        return result;
    }

    private async Task<Guid> PostAsync(IntercompanyTransactionType type, decimal amount, Guid fromAccount, Guid toAccount)
    {
        var created = await CreateAsync(type, amount, fromAccount, toAccount);
        Assert.True(created.IsSuccess, created.IsFailure ? created.FirstError.Message : null);

        var posted = await new PostIntercompanyTransactionCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider())
            .Handle(new PostIntercompanyTransactionCommand(created.Value), CancellationToken.None);
        Assert.True(posted.IsSuccess, posted.IsFailure ? posted.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();
        return created.Value;
    }

    private async Task<IntercompanyReconciliationDto> ReconcileAsync() =>
        (await new GetIntercompanyReconciliationQueryHandler(_fixture.DbContext).Handle(new GetIntercompanyReconciliationQuery(_periodId), CancellationToken.None)).Value;

    private async Task<ConsolidationDto> ConsolidateAsync() =>
        (await new GetConsolidationQueryHandler(_fixture.DbContext).Handle(new GetConsolidationQuery(_periodId), CancellationToken.None)).Value;

    /// <summary>An ordinary sale to an outside customer, booked to the hospital with no trading partner.</summary>
    private async Task PostExternalSaleAsync(decimal amount, Guid? companyId, Guid? partnerId = null)
    {
        var entry = JournalEntry.Create(id => $"JE-{id:N}", _periodId, Date, "External sale");
        entry.AddLine(JournalEntryLine.Create(_receivable, amount, 0m, "USD", 1m, amount, 0m, companyId: companyId, intercompanyPartnerId: partnerId));
        entry.AddLine(JournalEntryLine.Create(_revenue, 0m, amount, "USD", 1m, 0m, amount, companyId: companyId));
        entry.SubmitForApproval();
        entry.Approve();
        entry.Post(DateTimeOffset.UtcNow);
        _fixture.DbContext.JournalEntries.Add(entry);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task PostingACharge_BooksEachCompanysSideBalanced_TaggedWithTheOtherAsPartner()
    {
        var id = await PostAsync(IntercompanyTransactionType.Service, 1000m, _revenue, _expense);

        var transaction = await _fixture.DbContext.IntercompanyTransactions.AsNoTracking().SingleAsync(t => t.Id == id);
        Assert.Equal(IntercompanyTransactionStatus.Posted, transaction.Status);

        var lines = await _fixture.DbContext.JournalEntryLines.AsNoTracking().Where(l => l.JournalEntryId == transaction.JournalEntryId).ToListAsync();
        Assert.Equal(4, lines.Count);

        foreach (var company in new[] { _companyA, _companyB })
        {
            var own = lines.Where(l => l.CompanyId == company).ToList();
            Assert.Equal(own.Sum(l => l.BaseCurrencyDebitAmount), own.Sum(l => l.BaseCurrencyCreditAmount));
            Assert.All(own, l => Assert.Equal(company == _companyA ? _companyB : _companyA, l.IntercompanyPartnerId));
        }

        Assert.Equal(1000m, lines.Single(l => l.CompanyId == _companyA && l.AccountId == _dueFrom).DebitAmount);
        Assert.Equal(1000m, lines.Single(l => l.CompanyId == _companyA && l.AccountId == _revenue).CreditAmount);
        Assert.Equal(1000m, lines.Single(l => l.CompanyId == _companyB && l.AccountId == _expense).DebitAmount);
        Assert.Equal(1000m, lines.Single(l => l.CompanyId == _companyB && l.AccountId == _dueTo).CreditAmount);
    }

    [Fact]
    public async Task MatchedBooks_Reconcile_AndASettlementReducesWhatIsOwed()
    {
        await PostAsync(IntercompanyTransactionType.Service, 1000m, _revenue, _expense);
        await PostAsync(IntercompanyTransactionType.Settlement, 400m, _cash, _cash);

        var reconciliation = await ReconcileAsync();
        var pair = Assert.Single(reconciliation.Lines);
        Assert.Equal("HOSP", pair.CompanyA);
        Assert.Equal(600m, pair.BalanceSheetA);
        Assert.Equal(-600m, pair.BalanceSheetB);
        Assert.Equal(0m, pair.BalanceSheetDifference);
        Assert.Equal(-1000m, pair.ProfitAndLossA);
        Assert.Equal(1000m, pair.ProfitAndLossB);
        Assert.Equal(0m, reconciliation.TotalDifference);
    }

    [Fact]
    public async Task Consolidation_EliminatesIntercompanyBalancesAndTrading_AndKeepsOutsideBusiness()
    {
        await PostAsync(IntercompanyTransactionType.Service, 1000m, _revenue, _expense);
        await PostExternalSaleAsync(5000m, _companyA);
        await PostExternalSaleAsync(300m, companyId: null);

        var worksheet = await ConsolidateAsync();

        Assert.Equal(["HOSP", "LAB", "UNASSIGNED"], worksheet.Columns.Select(c => c.Code));
        Assert.Equal(0m, worksheet.EliminationsNet);

        var revenue = worksheet.Lines.Single(l => l.AccountId == _revenue);
        Assert.Equal([-6000m, 0m, -300m], revenue.Balances);
        Assert.Equal(1000m, revenue.Eliminations);
        Assert.Equal(-5300m, revenue.Consolidated);

        var dueFrom = worksheet.Lines.Single(l => l.AccountId == _dueFrom);
        Assert.Equal(0m, dueFrom.Consolidated);
        Assert.Equal(0m, worksheet.Lines.Single(l => l.AccountId == _expense).Consolidated);

        var group = worksheet.Summaries.Single(s => s.Column == "CONSOLIDATED");
        Assert.Equal(5300m, group.Revenue);
        Assert.Equal(0m, group.Expenses);
        Assert.Equal(5300m, group.Assets);
        Assert.Equal(0m, group.Liabilities);

        var hospital = worksheet.Summaries.Single(s => s.Column == "HOSP");
        Assert.Equal(6000m, hospital.Revenue);
        Assert.Equal(-1000m, worksheet.Summaries.Single(s => s.Column == "ELIMINATIONS").Revenue);
    }

    [Fact]
    public async Task VoidingATransaction_ReversesBothSidesWithTheirTags_SoNothingIsLeftToReconcile()
    {
        var id = await PostAsync(IntercompanyTransactionType.Loan, 250m, _cash, _cash);

        var voided = await new VoidIntercompanyTransactionCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider())
            .Handle(new VoidIntercompanyTransactionCommand(id, _periodId, Date), CancellationToken.None);
        Assert.True(voided.IsSuccess, voided.IsFailure ? voided.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var transaction = await _fixture.DbContext.IntercompanyTransactions.AsNoTracking().SingleAsync();
        Assert.Equal(IntercompanyTransactionStatus.Voided, transaction.Status);

        // The loan's cash is real group cash and carries no partner; the due balances do, on the reversal too.
        var reversalLines = await _fixture.DbContext.JournalEntryLines.AsNoTracking().Where(l => l.JournalEntryId == transaction.VoidJournalEntryId).ToListAsync();
        Assert.All(reversalLines, l => Assert.NotNull(l.CompanyId));
        Assert.All(reversalLines, l => Assert.Equal(l.AccountId != _cash, l.IntercompanyPartnerId is not null));

        var pair = Assert.Single((await ReconcileAsync()).Lines);
        Assert.Equal(0m, pair.BalanceSheetA);
        Assert.Equal(0m, pair.BalanceSheetB);
    }

    [Fact]
    public async Task ASideBookedByOnlyOneCompany_ShowsAsAReconciliationDifference()
    {
        await PostAsync(IntercompanyTransactionType.Service, 1000m, _revenue, _expense);
        await PostExternalSaleAsync(80m, _companyA, partnerId: _companyB);

        var pair = Assert.Single((await ReconcileAsync()).Lines);
        Assert.Equal(80m, pair.BalanceSheetDifference);
        Assert.NotEqual(0m, (await ConsolidateAsync()).EliminationsNet);
    }

    [Fact]
    public async Task WithNoDueFromDueToRule_OrTheSameCompanyTwice_DraftingIsRefused()
    {
        var same = await CreateAsync(IntercompanyTransactionType.Service, 10m, _revenue, _expense, from: _companyA, to: _companyA);
        Assert.True(same.IsFailure);

        _fixture.DbContext.PostingRules.RemoveRange(_fixture.DbContext.PostingRules);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var noRule = await CreateAsync(IntercompanyTransactionType.Service, 10m, _revenue, _expense);
        Assert.True(noRule.IsFailure);
        Assert.Equal("PostingRule.NoAccountConfigured", noRule.FirstError.Code);
    }

    [Fact]
    public async Task TradingMustUseRevenueAndExpense_AndLoansBalanceSheetAccounts()
    {
        var saleIntoCash = await CreateAsync(IntercompanyTransactionType.Sale, 10m, _revenue, _cash);
        Assert.Equal("Intercompany.AccountKind", saleIntoCash.FirstError.Code);

        var loanFromRevenue = await CreateAsync(IntercompanyTransactionType.Loan, 10m, _revenue, _cash);
        Assert.Equal("Intercompany.AccountKind", loanFromRevenue.FirstError.Code);
    }

    [Fact]
    public async Task ALoanAndItsRepayment_EliminateOnlyTheDueBalances_NotTheGroupsCash()
    {
        await PostAsync(IntercompanyTransactionType.Loan, 500m, _cash, _cash);
        await PostAsync(IntercompanyTransactionType.Settlement, 200m, _cash, _cash);

        var worksheet = await ConsolidateAsync();
        Assert.Equal(0m, worksheet.EliminationsNet);
        Assert.Equal(0m, worksheet.Lines.Single(l => l.AccountId == _cash).Eliminations);
        Assert.Equal(-300m, worksheet.Lines.Single(l => l.AccountId == _dueFrom).Eliminations);
        Assert.Equal(0m, worksheet.Lines.Single(l => l.AccountId == _dueFrom).Consolidated);
    }

    [Fact]
    public async Task ADraftCanBeCancelled_ButAPostedOneOnlyVoided()
    {
        var draft = await CreateAsync(IntercompanyTransactionType.Service, 10m, _revenue, _expense);
        var cancelled = await new CancelIntercompanyTransactionCommandHandler(_fixture.DbContext, _fixture.UnitOfWork)
            .Handle(new CancelIntercompanyTransactionCommand(draft.Value), CancellationToken.None);
        Assert.True(cancelled.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var posted = await PostAsync(IntercompanyTransactionType.Service, 10m, _revenue, _expense);
        var cancelPosted = await new CancelIntercompanyTransactionCommandHandler(_fixture.DbContext, _fixture.UnitOfWork)
            .Handle(new CancelIntercompanyTransactionCommand(posted), CancellationToken.None);
        Assert.True(cancelPosted.IsFailure);

        var listed = (await new ListIntercompanyTransactionsQueryHandler(_fixture.DbContext)
            .Handle(new ListIntercompanyTransactionsQuery(_companyB), CancellationToken.None)).Value;
        Assert.Equal(2, listed.Count);
        Assert.All(listed, t => Assert.Equal("HOSP", t.FromCompanyCode));
    }
}
