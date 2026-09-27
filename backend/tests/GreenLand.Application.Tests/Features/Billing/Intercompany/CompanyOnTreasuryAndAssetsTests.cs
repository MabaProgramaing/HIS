using GreenLand.Application.Features.Billing.Accruals.Commands.CreateAccrual;
using GreenLand.Application.Features.Billing.Accruals.Commands.ReverseAccrual;
using GreenLand.Application.Features.Billing.BankTransactions.Commands.RecordBankDeposit;
using GreenLand.Application.Features.Billing.BankTransactions.Commands.RecordBankTransfer;
using GreenLand.Application.Features.Billing.Companies;
using GreenLand.Application.Features.Billing.FiscalYears.Commands.CloseFiscalYear;
using GreenLand.Application.Features.Billing.FixedAssets.Commands.RunDepreciation;
using GreenLand.Application.Features.Billing.Intercompany;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.Intercompany;

/// <summary>Treasury, fixed-asset and accrual postings, and the year-end close, respect the company they belong to (spec §47).</summary>
public class CompanyOnTreasuryAndAssetsTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _yearId;
    private readonly Guid _periodId;
    private readonly Guid _hospital;
    private readonly Guid _lab;
    private readonly Guid _bankGl;
    private readonly Guid _otherBankGl;
    private readonly Guid _revenue;
    private readonly Guid _expense;
    private readonly Guid _retained;
    private readonly Guid _accrued;
    private readonly Guid _assetAccount;
    private readonly Guid _accumulated;
    private readonly Guid _depreciation;
    private readonly Guid _dueFrom;
    private readonly Guid _dueTo;

    private static readonly DateOnly Date = new(2026, 12, 31);

    public CompanyOnTreasuryAndAssetsTests()
    {
        var usd = Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var period = FiscalPeriod.Create(fiscalYear.Id, "2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var hospital = Company.Create("HOSP", "GreenLand Hospital");
        var lab = Company.Create("LAB", "GreenLand Labs");
        Account Make(string code, string name, AccountType type) => Account.Create(code, name, type, isPostingAccount: true);
        var bankGl = Make("1010", "Bank HOSP", AccountType.Asset);
        var otherBankGl = Make("1011", "Bank LAB", AccountType.Asset);
        var revenue = Make("4000", "Revenue", AccountType.Revenue);
        var expense = Make("5000", "Expense", AccountType.Expense);
        var retained = Make("3900", "Retained Earnings", AccountType.Equity);
        var accrued = Make("2400", "Accrued Expenses", AccountType.Liability);
        var assetAccount = Make("1500", "Equipment", AccountType.Asset);
        var accumulated = Make("1590", "Accumulated Depreciation", AccountType.Asset);
        var depreciation = Make("6100", "Depreciation Expense", AccountType.Expense);
        var dueFrom = Make("1350", "Intercompany Receivable", AccountType.Asset);
        var dueTo = Make("2350", "Intercompany Payable", AccountType.Liability);

        var hospitalBank = BankAccount.Create("HOSP-BANK", "Hospital bank", "Bank", "1", bankGl.Id);
        hospitalBank.AssignCompany(hospital.Id);
        var labBank = BankAccount.Create("LAB-BANK", "Lab bank", "Bank", "2", otherBankGl.Id);
        labBank.AssignCompany(lab.Id);
        var asset = FixedAsset.Create(
            "EQ-1", "Scanner", assetAccount.Id, accumulated.Id, depreciation.Id, new DateOnly(2026, 1, 1), 1200m, 0m, 12, new DateOnly(2026, 1, 1));

        _fixture.DbContext.Currencies.Add(usd);
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(period);
        _fixture.DbContext.Companies.AddRange(hospital, lab);
        _fixture.DbContext.Accounts.AddRange(bankGl, otherBankGl, revenue, expense, retained, accrued, assetAccount, accumulated, depreciation, dueFrom, dueTo);
        _fixture.DbContext.BankAccounts.AddRange(hospitalBank, labBank);
        _fixture.DbContext.FixedAssets.Add(asset);
        _fixture.DbContext.PostingRules.Add(PostingRule.Create(PostingRuleEvents.IntercompanyTransactionPosted, dueFrom.Id, dueTo.Id, null));
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        (_yearId, _periodId, _hospital, _lab) = (fiscalYear.Id, period.Id, hospital.Id, lab.Id);
        (_bankGl, _otherBankGl, _revenue, _expense, _retained, _accrued) = (bankGl.Id, otherBankGl.Id, revenue.Id, expense.Id, retained.Id, accrued.Id);
        (_assetAccount, _accumulated, _depreciation, _dueFrom, _dueTo) = (assetAccount.Id, accumulated.Id, depreciation.Id, dueFrom.Id, dueTo.Id);
    }

    public void Dispose() => _fixture.Dispose();

    private Task<List<JournalEntryLine>> LinesAsync(Guid entryId) =>
        _fixture.DbContext.JournalEntryLines.AsNoTracking().Where(l => l.JournalEntryId == entryId).ToListAsync();

    private async Task<Guid> BankIdAsync(string code) => (await _fixture.DbContext.BankAccounts.AsNoTracking().SingleAsync(b => b.Code == code)).Id;

    private async Task<Guid> DepositAsync(string bank, decimal amount)
    {
        var result = await new RecordBankDepositCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider())
            .Handle(new RecordBankDepositCommand(await BankIdAsync(bank), _periodId, Date, amount, _revenue, null, null), CancellationToken.None);
        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();
        return result.Value;
    }

    [Fact]
    public async Task ABankDeposit_PostsToTheBankAccountsCompany_AndATransferCannotCrossCompanies()
    {
        await DepositAsync("HOSP-BANK", 500m);

        var entry = await _fixture.DbContext.JournalEntries.AsNoTracking().SingleAsync();
        Assert.All(await LinesAsync(entry.Id), l => Assert.Equal(_hospital, l.CompanyId));

        var transfer = await new RecordBankTransferCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider())
            .Handle(new RecordBankTransferCommand(await BankIdAsync("HOSP-BANK"), await BankIdAsync("LAB-BANK"), _periodId, Date, 100m, null, null), CancellationToken.None);
        Assert.Equal("BankTransfer.DifferentCompanies", transfer.FirstError.Code);
    }

    [Fact]
    public async Task DepreciationFollowsTheAssetsCompany_AsAssignedAfterTheFact()
    {
        var assetId = (await _fixture.DbContext.FixedAssets.AsNoTracking().SingleAsync()).Id;

        var assigned = await new AssignCompanyCommandHandler(_fixture.DbContext, _fixture.UnitOfWork)
            .Handle(new AssignFixedAssetCompanyCommand(assetId, _lab), CancellationToken.None);
        Assert.True(assigned.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var run = await new RunDepreciationCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider())
            .Handle(new RunDepreciationCommand(assetId, _periodId, new DateOnly(2026, 1, 31)), CancellationToken.None);
        Assert.True(run.IsSuccess, run.IsFailure ? run.FirstError.Message : null);

        Assert.All(await LinesAsync(run.Value), l => Assert.Equal(_lab, l.CompanyId));

        var unknown = await new AssignCompanyCommandHandler(_fixture.DbContext, _fixture.UnitOfWork)
            .Handle(new AssignFixedAssetCompanyCommand(assetId, Guid.NewGuid()), CancellationToken.None);
        Assert.Equal("FixedAsset.InvalidCompany", unknown.FirstError.Code);
    }

    [Fact]
    public async Task AnAccrualAndItsReversal_StayInTheAccrualsCompany()
    {
        var created = await new CreateAccrualCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider())
            .Handle(new CreateAccrualCommand(AccrualType.ExpenseAccrual, _accrued, _expense, 80m, _periodId, Date, "Utilities", CompanyId: _hospital), CancellationToken.None);
        Assert.True(created.IsSuccess, created.IsFailure ? created.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var accrual = await _fixture.DbContext.Accruals.AsNoTracking().SingleAsync();
        Assert.Equal(_hospital, accrual.CompanyId);
        Assert.All(await LinesAsync(accrual.JournalEntryId), l => Assert.Equal(_hospital, l.CompanyId));

        var reversed = await new ReverseAccrualCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider())
            .Handle(new ReverseAccrualCommand(accrual.Id, _periodId, Date, null), CancellationToken.None);
        Assert.True(reversed.IsSuccess, reversed.IsFailure ? reversed.FirstError.Message : null);
        Assert.All(await LinesAsync(reversed.Value), l => Assert.Equal(_hospital, l.CompanyId));
    }

    [Fact]
    public async Task TheYearEndClose_ClosesEachCompanysOwnResult_AndKeepsIntercompanyTradingEliminable()
    {
        await DepositAsync("HOSP-BANK", 1000m);   // hospital revenue 1,000
        await DepositAsync("LAB-BANK", 250m);     // lab revenue 250

        var ic = await new CreateIntercompanyTransactionCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider())
            .Handle(new CreateIntercompanyTransactionCommand(IntercompanyTransactionType.Service, _hospital, _lab, Date, _periodId, 300m, _revenue, _expense), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();
        await new PostIntercompanyTransactionCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider())
            .Handle(new PostIntercompanyTransactionCommand(ic.Value), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var closed = await new CloseFiscalYearCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider())
            .Handle(new CloseFiscalYearCommand(_yearId, _retained, Date), CancellationToken.None);
        Assert.True(closed.IsSuccess, closed.IsFailure ? closed.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var lines = await _fixture.DbContext.JournalEntryLines.AsNoTracking().ToListAsync();
        decimal Net(Guid account, Guid? company) =>
            lines.Where(l => l.AccountId == account && l.CompanyId == company).Sum(l => l.BaseCurrencyCreditAmount - l.BaseCurrencyDebitAmount);

        // Every company's profit and loss is closed...
        Assert.Equal(0m, Net(_revenue, _hospital));
        Assert.Equal(0m, Net(_revenue, _lab));
        Assert.Equal(0m, Net(_expense, _lab));
        // ...into its own retained earnings: hospital 1,000 + 300 recharged, lab 250 - 300 paid.
        Assert.Equal(1300m, Net(_retained, _hospital));
        Assert.Equal(-50m, Net(_retained, _lab));

        // The intercompany part of retained earnings keeps its partner, so the group sees only outside profit.
        var worksheet = (await new GetConsolidationQueryHandler(_fixture.DbContext).Handle(new GetConsolidationQuery(_periodId), CancellationToken.None)).Value;
        Assert.Equal(0m, worksheet.EliminationsNet);
        Assert.Equal(-1250m, worksheet.Lines.Single(l => l.AccountId == _retained).Consolidated);
    }
}
