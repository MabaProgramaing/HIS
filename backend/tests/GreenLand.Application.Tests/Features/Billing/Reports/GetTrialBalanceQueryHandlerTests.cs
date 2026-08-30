using GreenLand.Application.Features.Billing.Reports.Queries.GetTrialBalance;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.Reports;

public class GetTrialBalanceQueryHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _fiscalYearId;
    private readonly Guid _januaryId;
    private readonly Guid _februaryId;
    private readonly Guid _cashId;
    private readonly Guid _revenueId;

    public GetTrialBalanceQueryHandlerTests()
    {
        var currency = Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var january = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var february = FiscalPeriod.Create(fiscalYear.Id, "February", new DateOnly(2026, 2, 1), new DateOnly(2026, 2, 28));
        var cash = Account.Create("1010", "Cash", AccountType.Asset, isPostingAccount: true);
        var revenue = Account.Create("4000", "Sales Revenue", AccountType.Revenue, isPostingAccount: true);

        _fixture.DbContext.Currencies.Add(currency);
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.AddRange(january, february);
        _fixture.DbContext.Accounts.AddRange(cash, revenue);
        _fixture.DbContext.SaveChanges();

        _fiscalYearId = fiscalYear.Id;
        _januaryId = january.Id;
        _februaryId = february.Id;
        _cashId = cash.Id;
        _revenueId = revenue.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private GetTrialBalanceQueryHandler CreateHandler() => new(_fixture.DbContext);

    private JournalEntry PostEntry(Guid fiscalPeriodId, DateOnly date, decimal amount, string? description = null)
    {
        var entry = JournalEntry.Create(id => $"JE-{id:N}", fiscalPeriodId, date, description);
        entry.AddLine(JournalEntryLine.Create(_cashId, amount, 0m, "USD", 1m, amount, 0m));
        entry.AddLine(JournalEntryLine.Create(_revenueId, 0m, amount, "USD", 1m, 0m, amount));
        entry.SubmitForApproval();
        entry.Approve();
        entry.Post(DateTimeOffset.UtcNow);
        return entry;
    }

    [Fact]
    public async Task Handle_SinglePeriodActivity_SumsCorrectlyPerAccount()
    {
        var entry = PostEntry(_januaryId, new DateOnly(2026, 1, 15), 500m);
        _fixture.DbContext.JournalEntries.Add(entry);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new GetTrialBalanceQuery(_januaryId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(_fiscalYearId, result.Value.FiscalYearId);
        Assert.Equal(500m, result.Value.TotalDebit);
        Assert.Equal(500m, result.Value.TotalCredit);
        Assert.Equal(2, result.Value.Lines.Count);

        var cashLine = result.Value.Lines.Single(l => l.AccountId == _cashId);
        Assert.Equal(500m, cashLine.TotalDebit);
        Assert.Equal(0m, cashLine.TotalCredit);
        Assert.Equal(500m, cashLine.Balance);
        Assert.Equal("Debit", cashLine.NormalBalance);

        var revenueLine = result.Value.Lines.Single(l => l.AccountId == _revenueId);
        Assert.Equal(500m, revenueLine.TotalCredit);
        Assert.Equal(-500m, revenueLine.Balance);
        Assert.Equal("Credit", revenueLine.NormalBalance);
    }

    [Fact]
    public async Task Handle_LaterPeriod_IncludesEarlierPeriodsActivityCumulatively()
    {
        var januaryEntry = PostEntry(_januaryId, new DateOnly(2026, 1, 15), 300m);
        var februaryEntry = PostEntry(_februaryId, new DateOnly(2026, 2, 10), 200m);
        _fixture.DbContext.JournalEntries.AddRange(januaryEntry, februaryEntry);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new GetTrialBalanceQuery(_februaryId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(500m, result.Value.TotalDebit);

        var cashLine = result.Value.Lines.Single(l => l.AccountId == _cashId);
        Assert.Equal(500m, cashLine.TotalDebit);
    }

    [Fact]
    public async Task Handle_EarlierPeriod_DoesNotIncludeLaterPeriodsActivity()
    {
        var januaryEntry = PostEntry(_januaryId, new DateOnly(2026, 1, 15), 300m);
        var februaryEntry = PostEntry(_februaryId, new DateOnly(2026, 2, 10), 200m);
        _fixture.DbContext.JournalEntries.AddRange(januaryEntry, februaryEntry);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new GetTrialBalanceQuery(_januaryId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(300m, result.Value.TotalDebit);
    }

    [Fact]
    public async Task Handle_ReversedEntry_IncludesBothOriginalAndReversalNettingToZero()
    {
        var original = PostEntry(_januaryId, new DateOnly(2026, 1, 15), 400m);
        _fixture.DbContext.JournalEntries.Add(original);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var trackedOriginal = await _fixture.DbContext.JournalEntries.Include(e => e.Lines).FirstAsync(e => e.Id == original.Id);
        var reversal = JournalEntry.CreateReversal(trackedOriginal, id => $"JE-{id:N}", _januaryId, new DateOnly(2026, 1, 16));
        reversal.SubmitForApproval();
        reversal.Approve();
        reversal.Post(DateTimeOffset.UtcNow);
        trackedOriginal.MarkReversed(reversal.Id);
        _fixture.DbContext.JournalEntries.Add(reversal);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new GetTrialBalanceQuery(_januaryId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var cashLine = result.Value.Lines.Single(l => l.AccountId == _cashId);
        Assert.Equal(400m, cashLine.TotalDebit);
        Assert.Equal(400m, cashLine.TotalCredit);
        Assert.Equal(0m, cashLine.Balance);
    }

    [Fact]
    public async Task Handle_CancelledEntry_IsExcluded()
    {
        var entry = JournalEntry.Create(id => $"JE-{id:N}", _januaryId, new DateOnly(2026, 1, 15));
        entry.AddLine(JournalEntryLine.Create(_cashId, 100m, 0m, "USD", 1m, 100m, 0m));
        entry.AddLine(JournalEntryLine.Create(_revenueId, 0m, 100m, "USD", 1m, 0m, 100m));
        entry.Cancel();
        _fixture.DbContext.JournalEntries.Add(entry);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new GetTrialBalanceQuery(_januaryId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value.Lines);
        Assert.Equal(0m, result.Value.TotalDebit);
    }

    [Fact]
    public async Task Handle_PriorFiscalYearHasActivity_CarriesItForwardAndStaysBalanced()
    {
        // A prior fiscal year (2025) with its own posted activity.
        var fiscalYear2025 = FiscalYear.Create("FY2025", "Fiscal Year 2025", new DateOnly(2025, 1, 1), new DateOnly(2025, 12, 31));
        var december2025 = FiscalPeriod.Create(fiscalYear2025.Id, "December 2025", new DateOnly(2025, 12, 1), new DateOnly(2025, 12, 31));
        _fixture.DbContext.FiscalYears.Add(fiscalYear2025);
        _fixture.DbContext.FiscalPeriods.Add(december2025);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var priorYearEntry = PostEntry(december2025.Id, new DateOnly(2025, 12, 15), 700m);
        _fixture.DbContext.JournalEntries.Add(priorYearEntry);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        // This fiscal year (2026, January): a further 300 of its own activity.
        var currentYearEntry = PostEntry(_januaryId, new DateOnly(2026, 1, 15), 300m);
        _fixture.DbContext.JournalEntries.Add(currentYearEntry);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new GetTrialBalanceQuery(_januaryId), CancellationToken.None);

        Assert.True(result.IsSuccess);

        // Cash carries forward from FY2025 even though nothing this fiscal year alone would explain 1000.
        var cashLine = result.Value.Lines.Single(l => l.AccountId == _cashId);
        Assert.Equal(1000m, cashLine.TotalDebit);

        // Still balances -- the whole point of a Trial Balance -- across the fiscal-year boundary.
        Assert.Equal(1000m, result.Value.TotalDebit);
        Assert.Equal(1000m, result.Value.TotalCredit);
    }

    [Fact]
    public async Task Handle_NonExistentPeriod_Fails()
    {
        var result = await CreateHandler().Handle(new GetTrialBalanceQuery(Guid.NewGuid()), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("TrialBalance.PeriodNotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
