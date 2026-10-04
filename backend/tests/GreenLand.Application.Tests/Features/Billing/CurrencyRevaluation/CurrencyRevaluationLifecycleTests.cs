using GreenLand.Application.Features.Billing.CurrencyRevaluation.Commands.RunCurrencyRevaluation;
using GreenLand.Application.Features.Billing.CurrencyRevaluation.Queries.ListCurrencyRevaluations;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.CurrencyRevaluation;

/// <summary>Proves spec §46's Period-End Currency Revaluation end to end: a real foreign-currency
/// exposure booked at one rate, revalued at a later, stronger rate (an Unrealized Gain), then
/// revalued again at a weaker rate (an Unrealized Loss) -- the second run's own math is the load-
/// bearing check, since it must net against the first run's own adjustment rather than the original
/// booked value, or it would double-count.</summary>
public class CurrencyRevaluationLifecycleTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _januaryId;
    private readonly Guid _foreignBankAccountId;
    private readonly Guid _ownerEquityAccountId;
    private readonly Guid _fxGainAccountId;
    private readonly Guid _fxLossAccountId;

    public CurrencyRevaluationLifecycleTests()
    {
        var usd = Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true);
        var eur = Currency.Create("EUR", "Euro", "€", 2, isBaseCurrency: false);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var january = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var foreignBankAccount = Account.Create("1050", "Foreign Bank Account (EUR)", AccountType.Asset, isPostingAccount: true);
        var ownerEquityAccount = Account.Create("3000", "Owner Equity", AccountType.Equity, isPostingAccount: true);
        var fxGainAccount = Account.Create("7100", "Unrealized FX Gain", AccountType.Revenue, isPostingAccount: true);
        var fxLossAccount = Account.Create("7900", "Unrealized FX Loss", AccountType.Expense, isPostingAccount: true);

        _fixture.DbContext.Currencies.AddRange(usd, eur);
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(january);
        _fixture.DbContext.Accounts.AddRange(foreignBankAccount, ownerEquityAccount, fxGainAccount, fxLossAccount);
        _fixture.DbContext.ExchangeRates.Add(ExchangeRate.Create("EUR", 1.10m, new DateOnly(2026, 1, 1), ExchangeRateSource.Manual));
        _fixture.DbContext.SaveChanges();

        _januaryId = january.Id;
        _foreignBankAccountId = foreignBankAccount.Id;
        _ownerEquityAccountId = ownerEquityAccount.Id;
        _fxGainAccountId = fxGainAccount.Id;
        _fxLossAccountId = fxLossAccount.Id;

        // The real transaction: 1000 EUR deposited on day 1 at 1.10, booked as 1100 USD (the other
        // side, Owner Equity, is plain USD -- only one side of a JE needs to carry a foreign amount).
        var entry = JournalEntry.Create(id => $"JE-{id:N}", _januaryId, new DateOnly(2026, 1, 1));
        entry.AddLine(JournalEntryLine.Create(_foreignBankAccountId, 1000m, 0m, "EUR", 1.10m, 1100m, 0m));
        entry.AddLine(JournalEntryLine.Create(_ownerEquityAccountId, 0m, 1100m, "USD", 1m, 0m, 1100m));
        entry.SubmitForApproval();
        entry.Approve();
        entry.Post(DateTimeOffset.UtcNow);
        _fixture.DbContext.JournalEntries.Add(entry);
        _fixture.DbContext.SaveChanges();

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private RunCurrencyRevaluationCommandHandler Handler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());
    private ListCurrencyRevaluationsQueryHandler ListHandler() => new(_fixture.DbContext);

    /// <summary>With a company, only that company's exposure on the account is revalued, and booked to it (spec §47).</summary>
    [Fact]
    public async Task Run_ForOneCompany_RevaluesOnlyItsExposure()
    {
        var lab = Company.Create("LAB", "GreenLand Labs");
        _fixture.DbContext.Companies.Add(lab);
        // The lab holds 500 EUR of its own on the same account, booked at 1.10.
        var entry = JournalEntry.Create(id => $"JE-{id:N}", _januaryId, new DateOnly(2026, 1, 2));
        entry.AddLine(JournalEntryLine.Create(_foreignBankAccountId, 500m, 0m, "EUR", 1.10m, 550m, 0m, companyId: lab.Id));
        entry.AddLine(JournalEntryLine.Create(_ownerEquityAccountId, 0m, 550m, "USD", 1m, 0m, 550m, companyId: lab.Id));
        entry.SubmitForApproval();
        entry.Approve();
        entry.Post(DateTimeOffset.UtcNow);
        _fixture.DbContext.JournalEntries.Add(entry);
        _fixture.DbContext.ExchangeRates.Add(ExchangeRate.Create("EUR", 1.20m, new DateOnly(2026, 1, 31), ExchangeRateSource.Manual));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await Handler().Handle(
            new RunCurrencyRevaluationCommand(_foreignBankAccountId, "EUR", _januaryId, new DateOnly(2026, 1, 31), _fxGainAccountId, _fxLossAccountId, lab.Id),
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        var lines = await _fixture.DbContext.JournalEntryLines.AsNoTracking().Where(l => l.JournalEntryId == result.Value).ToListAsync();
        Assert.Equal(50m, lines.Single(l => l.AccountId == _fxGainAccountId).CreditAmount); // 500 x 0.10, not the whole 1,500
        Assert.All(lines, l => Assert.Equal(lab.Id, l.CompanyId));

        // The rest of the account can still be revalued on its own run.
        var whole = await Handler().Handle(
            new RunCurrencyRevaluationCommand(_foreignBankAccountId, "EUR", _januaryId, new DateOnly(2026, 1, 31), _fxGainAccountId, _fxLossAccountId),
            CancellationToken.None);
        Assert.True(whole.IsSuccess, whole.IsFailure ? whole.FirstError.Message : null);
    }

    [Fact]
    public async Task Run_RateStrengthens_PostsUnrealizedGainAndUpdatesRunningTotal()
    {
        // EUR strengthens from 1.10 to 1.20 by month end: 1000 EUR should now read as 1200 USD, but
        // only 1100 is booked -- a 100 Unrealized Gain.
        _fixture.DbContext.ExchangeRates.Add(ExchangeRate.Create("EUR", 1.20m, new DateOnly(2026, 1, 31), ExchangeRateSource.Manual));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await Handler().Handle(
            new RunCurrencyRevaluationCommand(_foreignBankAccountId, "EUR", _januaryId, new DateOnly(2026, 1, 31), _fxGainAccountId, _fxLossAccountId),
            CancellationToken.None);

        Assert.True(result.IsSuccess);

        var journalEntry = await _fixture.DbContext.JournalEntries.Include(e => e.Lines).SingleAsync(e => e.SourceType == "CurrencyRevaluation");
        Assert.Equal(journalEntry.Id, result.Value);
        Assert.Equal(100m, journalEntry.Lines.Single(l => l.AccountId == _foreignBankAccountId).DebitAmount);
        Assert.Equal(100m, journalEntry.Lines.Single(l => l.AccountId == _fxGainAccountId).CreditAmount);

        var history = (await ListHandler().Handle(new ListCurrencyRevaluationsQuery(), CancellationToken.None)).Value;
        var run = Assert.Single(history);
        Assert.Equal(1000m, run.ForeignBalance);
        Assert.Equal(1.20m, run.RateUsed);
        Assert.Equal(100m, run.AdjustmentAmount);
    }

    [Fact]
    public async Task Run_SamePeriodEndTwice_SecondIsRejectedAsAlreadyRun()
    {
        _fixture.DbContext.ExchangeRates.Add(ExchangeRate.Create("EUR", 1.20m, new DateOnly(2026, 1, 31), ExchangeRateSource.Manual));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        await Handler().Handle(
            new RunCurrencyRevaluationCommand(_foreignBankAccountId, "EUR", _januaryId, new DateOnly(2026, 1, 31), _fxGainAccountId, _fxLossAccountId),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var duplicate = await Handler().Handle(
            new RunCurrencyRevaluationCommand(_foreignBankAccountId, "EUR", _januaryId, new DateOnly(2026, 1, 31), _fxGainAccountId, _fxLossAccountId),
            CancellationToken.None);

        Assert.True(duplicate.IsFailure);
        Assert.Equal("CurrencyRevaluation.AlreadyRun", duplicate.FirstError.Code);
    }

    [Fact]
    public async Task Run_RateWeakensAfterAPriorGain_NetsAgainstTheRunningTotalNotTheOriginalBooking()
    {
        // First revaluation (as above): +100 gain, account now carries 1200 USD for its 1000 EUR.
        _fixture.DbContext.ExchangeRates.Add(ExchangeRate.Create("EUR", 1.20m, new DateOnly(2026, 1, 31), ExchangeRateSource.Manual));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        await Handler().Handle(
            new RunCurrencyRevaluationCommand(_foreignBankAccountId, "EUR", _januaryId, new DateOnly(2026, 1, 31), _fxGainAccountId, _fxLossAccountId),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        // Second fiscal period, rate drops to 1.05: 1000 EUR is now only worth 1050, but 1200 is
        // currently booked -- a 150 loss, not a 50 loss against the ORIGINAL 1100 booking.
        var fiscalYear = await _fixture.DbContext.FiscalYears.FirstAsync();
        var february = FiscalPeriod.Create(fiscalYear.Id, "February", new DateOnly(2026, 2, 1), new DateOnly(2026, 2, 28));
        _fixture.DbContext.FiscalPeriods.Add(february);
        _fixture.DbContext.ExchangeRates.Add(ExchangeRate.Create("EUR", 1.05m, new DateOnly(2026, 2, 28), ExchangeRateSource.Manual));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var secondRun = await Handler().Handle(
            new RunCurrencyRevaluationCommand(_foreignBankAccountId, "EUR", february.Id, new DateOnly(2026, 2, 28), _fxGainAccountId, _fxLossAccountId),
            CancellationToken.None);

        Assert.True(secondRun.IsSuccess);

        var secondEntry = await _fixture.DbContext.JournalEntries.Include(e => e.Lines)
            .Where(e => e.SourceType == "CurrencyRevaluation")
            .OrderBy(e => e.EntryDate)
            .Skip(1)
            .SingleAsync();

        Assert.Equal(150m, secondEntry.Lines.Single(l => l.AccountId == _foreignBankAccountId).CreditAmount);
        Assert.Equal(150m, secondEntry.Lines.Single(l => l.AccountId == _fxLossAccountId).DebitAmount);

        // Net effect across both runs: 1100 (original) + 100 (gain) - 150 (loss) = 1050, exactly
        // 1000 EUR at the final 1.05 rate.
        var history = (await ListHandler().Handle(new ListCurrencyRevaluationsQuery(_foreignBankAccountId), CancellationToken.None)).Value;
        Assert.Equal(2, history.Count);
        Assert.Equal(-50m, history.Sum(h => h.AdjustmentAmount)); // net -50 across the two runs: +100 then -150.
    }

    [Fact]
    public async Task Run_RateUnchanged_IsRejectedAsNoAdjustmentNeeded()
    {
        // Same 1.10 rate, still effective -- 1000 EUR is still exactly 1100 USD, nothing to revalue.
        var result = await Handler().Handle(
            new RunCurrencyRevaluationCommand(_foreignBankAccountId, "EUR", _januaryId, new DateOnly(2026, 1, 31), _fxGainAccountId, _fxLossAccountId),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("CurrencyRevaluation.NoAdjustmentNeeded", result.FirstError.Code);
    }

    [Fact]
    public async Task Run_ForTheBaseCurrencyItself_IsRejected()
    {
        var result = await Handler().Handle(
            new RunCurrencyRevaluationCommand(_ownerEquityAccountId, "USD", _januaryId, new DateOnly(2026, 1, 31), _fxGainAccountId, _fxLossAccountId),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("CurrencyRevaluation.BaseCurrency", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
