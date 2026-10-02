using GreenLand.Application.Features.Billing.JournalEntries.Commands.CreateJournalEntry;
using GreenLand.Application.Features.Billing.JournalEntries.Commands.CreateSystemJournalEntry;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.JournalEntries;

public class CreateJournalEntryCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new();
    private readonly Guid _fiscalPeriodId;
    private readonly Guid _postingAccountAId;
    private readonly Guid _postingAccountBId;
    private readonly Guid _headerAccountId;
    private readonly Guid _costCenterId;
    private readonly Guid _companyId;

    public CreateJournalEntryCommandHandlerTests()
    {
        var currency = Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var fiscalPeriod = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var accountA = Account.Create("1010", "Cash", AccountType.Asset, isPostingAccount: true);
        var accountB = Account.Create("4000", "Sales Revenue", AccountType.Revenue, isPostingAccount: true);
        var header = Account.Create("1000", "Assets", AccountType.Asset, isPostingAccount: false);
        var costCenter = CostCenter.Create("CC1", "Operations", null);
        var company = Company.Create("CO1", "Head Office");

        _fixture.DbContext.Currencies.Add(currency);
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(fiscalPeriod);
        _fixture.DbContext.Accounts.AddRange(accountA, accountB, header);
        _fixture.DbContext.BillingCostCenters.Add(costCenter);
        _fixture.DbContext.Companies.Add(company);
        _fixture.DbContext.SaveChanges();

        _fiscalPeriodId = fiscalPeriod.Id;
        _postingAccountAId = accountA.Id;
        _postingAccountBId = accountB.Id;
        _headerAccountId = header.Id;
        _costCenterId = costCenter.Id;
        _companyId = company.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    // The rule moved into CreateSystemJournalEntryCommandHandler (HIS-182); this handler is now the
    // permission-gated entry point that supplies the caller as the drafter, so it is wired to the inner
    // handler rather than to the repositories.
    private CreateJournalEntryCommandHandler CreateHandler() =>
        new(new CreateSystemJournalEntryCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, new FakeDateTimeProvider()), _currentUser);

    private static CreateJournalEntryLineInput Line(
        Guid accountId, decimal debit, decimal credit, string currency = "USD", Guid? costCenterId = null, Guid? companyId = null) =>
        new(accountId, debit, credit, currency, null, costCenterId, CompanyId: companyId);

    [Fact]
    public async Task Handle_ValidBalancedLines_CreatesDraftEntry()
    {
        var command = new CreateJournalEntryCommand(_fiscalPeriodId, new DateOnly(2026, 1, 10), "Test entry",
            [Line(_postingAccountAId, 100m, 0m), Line(_postingAccountBId, 0m, 100m)]);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var entry = await _fixture.DbContext.JournalEntries.Include(e => e.Lines).FirstAsync(e => e.Id == result.Value);
        Assert.Equal(JournalEntryStatus.Draft, entry.Status);
        Assert.Equal(2, entry.Lines.Count);
    }

    [Fact]
    public async Task Handle_NonPostingAccount_FailsValidation()
    {
        var command = new CreateJournalEntryCommand(_fiscalPeriodId, new DateOnly(2026, 1, 10), null,
            [Line(_headerAccountId, 100m, 0m), Line(_postingAccountBId, 0m, 100m)]);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("JournalEntry.NotPostingAccount", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_NonBaseCurrencyWithoutRate_FailsValidation()
    {
        _fixture.DbContext.Currencies.Add(Currency.Create("EUR", "Euro", "€", 2, isBaseCurrency: false));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var command = new CreateJournalEntryCommand(_fiscalPeriodId, new DateOnly(2026, 1, 10), null,
            [Line(_postingAccountAId, 100m, 0m, "EUR"), Line(_postingAccountBId, 0m, 100m, "EUR")]);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("JournalEntry.NoExchangeRate", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_NonBaseCurrencyWithRate_ConvertsToBaseCurrencyAmounts()
    {
        _fixture.DbContext.Currencies.Add(Currency.Create("EUR", "Euro", "€", 2, isBaseCurrency: false));
        _fixture.DbContext.ExchangeRates.Add(ExchangeRate.Create("EUR", 1.08m, new DateOnly(2026, 1, 1), ExchangeRateSource.Manual));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var command = new CreateJournalEntryCommand(_fiscalPeriodId, new DateOnly(2026, 1, 10), null,
            [Line(_postingAccountAId, 100m, 0m, "EUR"), Line(_postingAccountBId, 0m, 100m, "EUR")]);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var entry = await _fixture.DbContext.JournalEntries.Include(e => e.Lines).FirstAsync(e => e.Id == result.Value);
        var debitLine = entry.Lines.Single(l => l.DebitAmount > 0);
        Assert.Equal(1.08m, debitLine.ExchangeRate);
        Assert.Equal(108.00m, debitLine.BaseCurrencyDebitAmount);
    }

    [Fact]
    public async Task Handle_InvalidCostCenter_FailsValidation()
    {
        var command = new CreateJournalEntryCommand(_fiscalPeriodId, new DateOnly(2026, 1, 10), null,
            [Line(_postingAccountAId, 100m, 0m, costCenterId: Guid.NewGuid()), Line(_postingAccountBId, 0m, 100m)]);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("JournalEntry.InvalidCostCenter", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_ValidCostCenter_IsCarriedOnLine()
    {
        var command = new CreateJournalEntryCommand(_fiscalPeriodId, new DateOnly(2026, 1, 10), null,
            [Line(_postingAccountAId, 100m, 0m, costCenterId: _costCenterId), Line(_postingAccountBId, 0m, 100m)]);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var entry = await _fixture.DbContext.JournalEntries.Include(e => e.Lines).FirstAsync(e => e.Id == result.Value);
        Assert.Equal(_costCenterId, entry.Lines.Single(l => l.DebitAmount > 0).CostCenterId);
    }

    /// <summary>Company represents the other ten spec §7 dimensions added alongside Cost/Profit
    /// Center -- each follows the identical existence-check-then-carry-through path in
    /// <c>JournalEntryBuilder</c>, so one representative case here plus each dimension's own
    /// domain/command-handler tests is real coverage without ten near-identical copies of this test.</summary>
    [Fact]
    public async Task Handle_InvalidCompany_FailsValidation()
    {
        var command = new CreateJournalEntryCommand(_fiscalPeriodId, new DateOnly(2026, 1, 10), null,
            [Line(_postingAccountAId, 100m, 0m, companyId: Guid.NewGuid()), Line(_postingAccountBId, 0m, 100m)]);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("JournalEntry.InvalidCompany", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_ValidCompany_IsCarriedOnLine()
    {
        var command = new CreateJournalEntryCommand(_fiscalPeriodId, new DateOnly(2026, 1, 10), null,
            [Line(_postingAccountAId, 100m, 0m, companyId: _companyId), Line(_postingAccountBId, 0m, 100m)]);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var entry = await _fixture.DbContext.JournalEntries.Include(e => e.Lines).FirstAsync(e => e.Id == result.Value);
        Assert.Equal(_companyId, entry.Lines.Single(l => l.DebitAmount > 0).CompanyId);
    }

    public void Dispose() => _fixture.Dispose();
}
