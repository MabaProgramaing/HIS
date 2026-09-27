using GreenLand.Application.Features.Billing.Companies.Commands.SetCompanyReportingCurrency;
using GreenLand.Application.Features.Billing.Currencies;
using GreenLand.Application.Features.Billing.Reports.Queries.GetBalanceSheet;
using GreenLand.Application.Features.Billing.Reports.Queries.GetTrialBalance;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.Reports;

/// <summary>Spec §44 Reporting Currency: a company can also have its statements shown translated into a second
/// currency, alongside the base-currency figures that remain the ledger of record.</summary>
public class ReportingCurrencyTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _periodId;
    private readonly Guid _cashId;
    private readonly Guid _revenueId;
    private readonly Guid _companyId;

    public ReportingCurrencyTests()
    {
        var db = _fixture.DbContext;
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var period = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var cash = Account.Create("1010", "Cash", AccountType.Asset, isPostingAccount: true);
        var revenue = Account.Create("4000", "Sales Revenue", AccountType.Revenue, isPostingAccount: true);
        var company = Company.Create("MAIN", "Main Co");

        db.Currencies.AddRange(
            Currency.Create("JOD", "Jordanian Dinar", "JD", 3, isBaseCurrency: true),
            Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: false));
        db.ExchangeRates.Add(ExchangeRate.Create("USD", 0.71m, new DateOnly(2026, 1, 1), ExchangeRateSource.Manual));
        db.FiscalYears.Add(fiscalYear);
        db.FiscalPeriods.Add(period);
        db.Accounts.AddRange(cash, revenue);
        db.Companies.Add(company);
        db.SaveChanges();
        db.ChangeTracker.Clear();

        (_periodId, _cashId, _revenueId, _companyId) = (period.Id, cash.Id, revenue.Id, company.Id);
    }

    public void Dispose() => _fixture.Dispose();

    private void PostEntry(decimal amount, Guid? companyId)
    {
        var entry = JournalEntry.Create(id => $"JE-{id:N}", _periodId, new DateOnly(2026, 1, 15));
        entry.AddLine(JournalEntryLine.Create(_cashId, amount, 0m, "JOD", 1m, amount, 0m, companyId: companyId));
        entry.AddLine(JournalEntryLine.Create(_revenueId, 0m, amount, "JOD", 1m, 0m, amount, companyId: companyId));
        entry.SubmitForApproval();
        entry.Approve();
        entry.Post(DateTimeOffset.UtcNow);
        _fixture.DbContext.JournalEntries.Add(entry);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task TrialBalance_WithAnExplicitReportingCurrency_TranslatesTheTotals()
    {
        PostEntry(710m, companyId: null);

        var result = await new GetTrialBalanceQueryHandler(_fixture.DbContext)
            .Handle(new GetTrialBalanceQuery(_periodId, ReportingCurrencyCode: "USD"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("USD", result.Value.ReportingCurrencyCode);
        Assert.Equal(1000m, result.Value.TotalDebitReportingCurrency);
        Assert.Equal(1000m, result.Value.TotalCreditReportingCurrency);
        // Base-currency figures are untouched.
        Assert.Equal(710m, result.Value.TotalDebit);
    }

    [Fact]
    public async Task TrialBalance_WithNoReportingCurrencyRequestedOrConfigured_LeavesTheFieldsNull()
    {
        PostEntry(710m, companyId: null);

        var result = await new GetTrialBalanceQueryHandler(_fixture.DbContext).Handle(new GetTrialBalanceQuery(_periodId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Null(result.Value.ReportingCurrencyCode);
        Assert.Null(result.Value.TotalDebitReportingCurrency);
    }

    [Fact]
    public async Task TrialBalance_FilteredByACompanyWithAConfiguredReportingCurrency_TranslatesWithoutBeingAsked()
    {
        var setCompanyReportingCurrency = await new SetCompanyReportingCurrencyCommandHandler(_fixture.DbContext, _fixture.UnitOfWork)
            .Handle(new SetCompanyReportingCurrencyCommand(_companyId, "USD"), CancellationToken.None);
        Assert.True(setCompanyReportingCurrency.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        PostEntry(355m, companyId: _companyId);

        var result = await new GetTrialBalanceQueryHandler(_fixture.DbContext)
            .Handle(new GetTrialBalanceQuery(_periodId, CompanyId: _companyId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("USD", result.Value.ReportingCurrencyCode);
        Assert.Equal(500m, result.Value.TotalDebitReportingCurrency);
    }

    [Fact]
    public async Task TrialBalance_ExplicitReportingCurrency_OverridesTheCompanysConfiguredOne()
    {
        _fixture.DbContext.ExchangeRates.Add(ExchangeRate.Create("EUR", 0.65m, new DateOnly(2026, 1, 1), ExchangeRateSource.Manual));
        _fixture.DbContext.Currencies.Add(Currency.Create("EUR", "Euro", "€", 2, isBaseCurrency: false));
        await _fixture.DbContext.SaveChangesAsync();

        await new SetCompanyReportingCurrencyCommandHandler(_fixture.DbContext, _fixture.UnitOfWork)
            .Handle(new SetCompanyReportingCurrencyCommand(_companyId, "USD"), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        PostEntry(650m, companyId: _companyId);

        var result = await new GetTrialBalanceQueryHandler(_fixture.DbContext)
            .Handle(new GetTrialBalanceQuery(_periodId, CompanyId: _companyId, ReportingCurrencyCode: "EUR"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("EUR", result.Value.ReportingCurrencyCode);
        Assert.Equal(1000m, result.Value.TotalDebitReportingCurrency);
    }

    [Fact]
    public async Task TrialBalance_ReportingCurrencyWithNoExchangeRateRecorded_Fails()
    {
        PostEntry(710m, companyId: null);
        _fixture.DbContext.Currencies.Add(Currency.Create("GBP", "Pound Sterling", "£", 2, isBaseCurrency: false));
        await _fixture.DbContext.SaveChangesAsync();

        var result = await new GetTrialBalanceQueryHandler(_fixture.DbContext)
            .Handle(new GetTrialBalanceQuery(_periodId, ReportingCurrencyCode: "GBP"), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("DocumentCurrency.NoExchangeRate", result.FirstError.Code);
    }

    [Fact]
    public async Task ReportingCurrencyIsTheBaseCurrency_IsIdentityWithNoRateNeeded()
    {
        PostEntry(710m, companyId: null);

        var result = await new GetTrialBalanceQueryHandler(_fixture.DbContext)
            .Handle(new GetTrialBalanceQuery(_periodId, ReportingCurrencyCode: "JOD"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(710m, result.Value.TotalDebitReportingCurrency);
    }

    [Fact]
    public async Task BalanceSheet_WithAReportingCurrency_TranslatesAssetsLiabilitiesAndEquity()
    {
        PostEntry(710m, companyId: null);

        var result = await new GetBalanceSheetQueryHandler(_fixture.DbContext)
            .Handle(new GetBalanceSheetQuery(_periodId, ReportingCurrencyCode: "USD"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("USD", result.Value.ReportingCurrencyCode);
        Assert.Equal(1000m, result.Value.TotalAssetsReportingCurrency);
    }

    [Fact]
    public async Task SetCompanyReportingCurrency_ToAnUnknownCurrency_IsRejected()
    {
        var result = await new SetCompanyReportingCurrencyCommandHandler(_fixture.DbContext, _fixture.UnitOfWork)
            .Handle(new SetCompanyReportingCurrencyCommand(_companyId, "XXX"), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Company.InvalidReportingCurrency", result.FirstError.Code);
    }

    [Fact]
    public async Task SetCompanyReportingCurrency_ToNull_ClearsIt()
    {
        await new SetCompanyReportingCurrencyCommandHandler(_fixture.DbContext, _fixture.UnitOfWork)
            .Handle(new SetCompanyReportingCurrencyCommand(_companyId, "USD"), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var cleared = await new SetCompanyReportingCurrencyCommandHandler(_fixture.DbContext, _fixture.UnitOfWork)
            .Handle(new SetCompanyReportingCurrencyCommand(_companyId, null), CancellationToken.None);
        Assert.True(cleared.IsSuccess);

        var company = await _fixture.DbContext.Companies.AsNoTracking().SingleAsync(c => c.Id == _companyId);
        Assert.Null(company.ReportingCurrencyCode);
    }
}
