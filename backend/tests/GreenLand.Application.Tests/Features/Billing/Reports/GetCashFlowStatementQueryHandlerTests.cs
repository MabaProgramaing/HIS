using GreenLand.Application.Features.Billing.Reports.Queries.GetCashFlowStatement;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Tests.Features.Billing.Reports;

public class GetCashFlowStatementQueryHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _januaryId;
    private readonly Guid _cashId;
    private readonly Guid _bankId;
    private readonly Guid _revenueId;
    private readonly Guid _equipmentId;
    private readonly Guid _loanId;
    private readonly Guid _receivableId;

    public GetCashFlowStatementQueryHandlerTests()
    {
        var currency = Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var january = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));

        var cash = Account.Create("1010", "Cash", AccountType.Asset, isPostingAccount: true, isCashAccount: true);
        var bank = Account.Create("1020", "Bank", AccountType.Asset, isPostingAccount: true, isCashAccount: true);
        var revenue = Account.Create("4000", "Sales Revenue", AccountType.Revenue, isPostingAccount: true, cashFlowCategory: CashFlowCategory.Operating);
        var equipment = Account.Create("1500", "Equipment", AccountType.Asset, isPostingAccount: true, cashFlowCategory: CashFlowCategory.Investing);
        var loan = Account.Create("2500", "Bank Loan", AccountType.Liability, isPostingAccount: true, cashFlowCategory: CashFlowCategory.Financing);
        var receivable = Account.Create("1200", "Accounts Receivable", AccountType.Asset, isPostingAccount: true);

        _fixture.DbContext.Currencies.Add(currency);
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(january);
        _fixture.DbContext.Accounts.AddRange(cash, bank, revenue, equipment, loan, receivable);
        _fixture.DbContext.SaveChanges();

        _januaryId = january.Id;
        _cashId = cash.Id;
        _bankId = bank.Id;
        _revenueId = revenue.Id;
        _equipmentId = equipment.Id;
        _loanId = loan.Id;
        _receivableId = receivable.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private GetCashFlowStatementQueryHandler CreateHandler() => new(_fixture.DbContext);

    private JournalEntry PostEntry(Action<JournalEntry> addLines)
    {
        var entry = JournalEntry.Create(id => $"JE-{id:N}", _januaryId, new DateOnly(2026, 1, 5));
        addLines(entry);
        entry.SubmitForApproval();
        entry.Approve();
        entry.Post(DateTimeOffset.UtcNow);
        return entry;
    }

    [Fact]
    public async Task Handle_MixOfCategories_ClassifiesEachAndReconcilesToEndingCash()
    {
        // Operating: a cash sale.
        var operatingEntry = PostEntry(e =>
        {
            e.AddLine(JournalEntryLine.Create(_cashId, 500m, 0m, "USD", 1m, 500m, 0m));
            e.AddLine(JournalEntryLine.Create(_revenueId, 0m, 500m, "USD", 1m, 0m, 500m));
        });

        // Investing: buying equipment with cash.
        var investingEntry = PostEntry(e =>
        {
            e.AddLine(JournalEntryLine.Create(_equipmentId, 200m, 0m, "USD", 1m, 200m, 0m));
            e.AddLine(JournalEntryLine.Create(_cashId, 0m, 200m, "USD", 1m, 0m, 200m));
        });

        // Financing: drawing down a bank loan.
        var financingEntry = PostEntry(e =>
        {
            e.AddLine(JournalEntryLine.Create(_cashId, 1000m, 0m, "USD", 1m, 1000m, 0m));
            e.AddLine(JournalEntryLine.Create(_loanId, 0m, 1000m, "USD", 1m, 0m, 1000m));
        });

        // Uncategorized: collecting a receivable nobody has tagged with a CashFlowCategory yet.
        var uncategorizedEntry = PostEntry(e =>
        {
            e.AddLine(JournalEntryLine.Create(_cashId, 150m, 0m, "USD", 1m, 150m, 0m));
            e.AddLine(JournalEntryLine.Create(_receivableId, 0m, 150m, "USD", 1m, 0m, 150m));
        });

        // A pure accrual that never touches cash -- must not appear anywhere, even though Revenue
        // is tagged Operating, since this entry has no cash-account line at all.
        var accrualEntry = PostEntry(e =>
        {
            e.AddLine(JournalEntryLine.Create(_receivableId, 80m, 0m, "USD", 1m, 80m, 0m));
            e.AddLine(JournalEntryLine.Create(_revenueId, 0m, 80m, "USD", 1m, 0m, 80m));
        });

        // An inter-cash-account transfer -- both sides are cash accounts, so it must not show up in
        // any category (it doesn't change the total cash position, just which cash account holds it).
        var transferEntry = PostEntry(e =>
        {
            e.AddLine(JournalEntryLine.Create(_bankId, 300m, 0m, "USD", 1m, 300m, 0m));
            e.AddLine(JournalEntryLine.Create(_cashId, 0m, 300m, "USD", 1m, 0m, 300m));
        });

        _fixture.DbContext.JournalEntries.AddRange(operatingEntry, investingEntry, financingEntry, uncategorizedEntry, accrualEntry, transferEntry);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new GetCashFlowStatementQuery(_januaryId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var dto = result.Value;

        var operatingLine = Assert.Single(dto.OperatingActivities);
        Assert.Equal(_revenueId, operatingLine.AccountId);
        Assert.Equal(500m, operatingLine.Amount);
        Assert.Equal(500m, dto.NetOperatingCashFlow);

        var investingLine = Assert.Single(dto.InvestingActivities);
        Assert.Equal(_equipmentId, investingLine.AccountId);
        Assert.Equal(-200m, investingLine.Amount);
        Assert.Equal(-200m, dto.NetInvestingCashFlow);

        var financingLine = Assert.Single(dto.FinancingActivities);
        Assert.Equal(_loanId, financingLine.AccountId);
        Assert.Equal(1000m, financingLine.Amount);
        Assert.Equal(1000m, dto.NetFinancingCashFlow);

        var uncategorizedLine = Assert.Single(dto.UncategorizedActivities);
        Assert.Equal(_receivableId, uncategorizedLine.AccountId);
        Assert.Equal(150m, uncategorizedLine.Amount);
        Assert.Equal(150m, dto.NetUncategorizedCashFlow);

        Assert.Equal(0m, dto.BeginningCash);
        Assert.Equal(1450m, dto.EndingCash);
        Assert.Equal(1450m, dto.NetChangeInCash);

        // The four categorized totals must reconcile exactly to the net change in cash -- proof the
        // classification didn't lose or double-count anything double-entry already guaranteed.
        Assert.Equal(dto.NetChangeInCash, dto.NetOperatingCashFlow + dto.NetInvestingCashFlow + dto.NetFinancingCashFlow + dto.NetUncategorizedCashFlow);
    }

    [Fact]
    public async Task Handle_PriorFiscalYearHasCashActivity_CarriesItForwardAsBeginningCash()
    {
        // A prior fiscal year (2025) with its own posted cash activity -- 800 in cash by the time it ends.
        var fiscalYear2025 = FiscalYear.Create("FY2025", "Fiscal Year 2025", new DateOnly(2025, 1, 1), new DateOnly(2025, 12, 31));
        var december2025 = FiscalPeriod.Create(fiscalYear2025.Id, "December 2025", new DateOnly(2025, 12, 1), new DateOnly(2025, 12, 31));
        _fixture.DbContext.FiscalYears.Add(fiscalYear2025);
        _fixture.DbContext.FiscalPeriods.Add(december2025);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var priorYearEntry = JournalEntry.Create(id => $"JE-{id:N}", december2025.Id, new DateOnly(2025, 12, 15));
        priorYearEntry.AddLine(JournalEntryLine.Create(_cashId, 800m, 0m, "USD", 1m, 800m, 0m));
        priorYearEntry.AddLine(JournalEntryLine.Create(_revenueId, 0m, 800m, "USD", 1m, 0m, 800m));
        priorYearEntry.SubmitForApproval();
        priorYearEntry.Approve();
        priorYearEntry.Post(DateTimeOffset.UtcNow);
        _fixture.DbContext.JournalEntries.Add(priorYearEntry);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        // This fiscal year (2026, January): a further 500 cash sale.
        var currentYearEntry = PostEntry(e =>
        {
            e.AddLine(JournalEntryLine.Create(_cashId, 500m, 0m, "USD", 1m, 500m, 0m));
            e.AddLine(JournalEntryLine.Create(_revenueId, 0m, 500m, "USD", 1m, 0m, 500m));
        });
        _fixture.DbContext.JournalEntries.Add(currentYearEntry);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new GetCashFlowStatementQuery(_januaryId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(800m, result.Value.BeginningCash);
        Assert.Equal(500m, result.Value.NetChangeInCash); // only this fiscal year's own activity
        Assert.Equal(1300m, result.Value.EndingCash); // 800 carried forward + 500 this year
    }

    [Fact]
    public async Task Handle_NonExistentPeriod_Fails()
    {
        var result = await CreateHandler().Handle(new GetCashFlowStatementQuery(Guid.NewGuid()), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("CashFlowStatement.PeriodNotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
