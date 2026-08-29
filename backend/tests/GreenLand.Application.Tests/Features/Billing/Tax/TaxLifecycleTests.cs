using GreenLand.Application.Features.Billing.Tax.Commands.CreateTaxCode;
using GreenLand.Application.Features.Billing.Tax.Commands.RecordTaxTransaction;
using GreenLand.Application.Features.Billing.Tax.Commands.SetTaxCodeActive;
using GreenLand.Application.Features.Billing.Tax.Queries.GetTaxSummary;
using GreenLand.Application.Features.Billing.Tax.Queries.ListTaxCodes;
using GreenLand.Application.Features.Billing.Tax.Queries.ListTaxTransactions;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.Tax;

/// <summary>Walks a tax code from creation through recording real Output/Input tax transactions to
/// a live Tax Summary, checking the exact JE debit/credit amounts and
/// Output/Input/Net-Payable arithmetic -- the same "prove the arithmetic for real" bar this
/// session's other ledger-shaped slices set.</summary>
public class TaxLifecycleTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _fiscalYearId;
    private readonly Guid _januaryId;
    private readonly Guid _februaryId;
    private readonly Guid _taxPayableId;
    private readonly Guid _taxReceivableId;
    private readonly Guid _clearingAccountId;

    public TaxLifecycleTests()
    {
        var currency = Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var january = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var february = FiscalPeriod.Create(fiscalYear.Id, "February", new DateOnly(2026, 2, 1), new DateOnly(2026, 2, 28));
        var taxPayable = Account.Create("2300", "VAT Payable", AccountType.Liability, isPostingAccount: true);
        var taxReceivable = Account.Create("1400", "VAT Receivable", AccountType.Asset, isPostingAccount: true);
        var clearing = Account.Create("1010", "Cash", AccountType.Asset, isPostingAccount: true);

        _fixture.DbContext.Currencies.Add(currency);
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.AddRange(january, february);
        _fixture.DbContext.Accounts.AddRange(taxPayable, taxReceivable, clearing);
        _fixture.DbContext.SaveChanges();

        _fiscalYearId = fiscalYear.Id;
        _januaryId = january.Id;
        _februaryId = february.Id;
        _taxPayableId = taxPayable.Id;
        _taxReceivableId = taxReceivable.Id;
        _clearingAccountId = clearing.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private CreateTaxCodeCommandHandler CreateTaxCodeHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);
    private SetTaxCodeActiveCommandHandler SetActiveHandler() => new(_fixture.UnitOfWork);
    private RecordTaxTransactionCommandHandler RecordHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());
    private ListTaxCodesQueryHandler ListTaxCodesHandler() => new(_fixture.DbContext);
    private ListTaxTransactionsQueryHandler ListTransactionsHandler() => new(_fixture.DbContext);
    private GetTaxSummaryQueryHandler SummaryHandler() => new(_fixture.DbContext);

    [Fact]
    public async Task FullLifecycle_CreateTaxCodeRecordOutputAndInputTax_ComputesExactSummary()
    {
        var createResult = await CreateTaxCodeHandler().Handle(
            new CreateTaxCodeCommand("VAT15", "Standard VAT", 15m, new DateOnly(2026, 1, 1), null), CancellationToken.None);
        Assert.True(createResult.IsSuccess);
        var taxCodeId = createResult.Value;
        _fixture.DbContext.ChangeTracker.Clear();

        var taxCodes = (await ListTaxCodesHandler().Handle(new ListTaxCodesQuery(false), CancellationToken.None)).Value;
        Assert.Single(taxCodes);
        Assert.Equal(15m, taxCodes[0].Rate);

        // Output tax: sold 1000 in January, VAT owed = 150. Dr Cash 150 / Cr VAT Payable 150.
        var outputResult = await RecordHandler().Handle(
            new RecordTaxTransactionCommand(taxCodeId, TaxDirection.Output, new DateOnly(2026, 1, 10), 1000m, _januaryId, _taxPayableId, _clearingAccountId, "Sale to Acme"),
            CancellationToken.None);
        Assert.True(outputResult.IsSuccess);

        var outputEntry = await _fixture.DbContext.JournalEntries.Include(e => e.Lines).SingleAsync(e => e.SourceType == "TaxTransaction");
        Assert.Equal(150m, outputEntry.Lines.Single(l => l.AccountId == _clearingAccountId).DebitAmount);
        Assert.Equal(150m, outputEntry.Lines.Single(l => l.AccountId == _taxPayableId).CreditAmount);

        // Input tax: purchased 400 in January, reclaimable VAT = 60. Dr VAT Receivable 60 / Cr Cash 60.
        var inputResult = await RecordHandler().Handle(
            new RecordTaxTransactionCommand(taxCodeId, TaxDirection.Input, new DateOnly(2026, 1, 20), 400m, _januaryId, _taxReceivableId, _clearingAccountId, "Purchase from Supplier"),
            CancellationToken.None);
        Assert.True(inputResult.IsSuccess);

        var inputEntry = await _fixture.DbContext.JournalEntries.Include(e => e.Lines).SingleAsync(e => e.Id != outputEntry.Id);
        Assert.Equal(60m, inputEntry.Lines.Single(l => l.AccountId == _taxReceivableId).DebitAmount);
        Assert.Equal(60m, inputEntry.Lines.Single(l => l.AccountId == _clearingAccountId).CreditAmount);

        var januarySummary = await SummaryHandler().Handle(new GetTaxSummaryQuery(_januaryId), CancellationToken.None);
        Assert.True(januarySummary.IsSuccess);
        Assert.Equal(150m, januarySummary.Value.TotalOutputTax);
        Assert.Equal(60m, januarySummary.Value.TotalInputTax);
        Assert.Equal(90m, januarySummary.Value.NetTaxPayable);

        // February: another 300 of output tax at 15% = 45, cumulative through February.
        await RecordHandler().Handle(
            new RecordTaxTransactionCommand(taxCodeId, TaxDirection.Output, new DateOnly(2026, 2, 5), 300m, _februaryId, _taxPayableId, _clearingAccountId, null),
            CancellationToken.None);

        var februarySummary = (await SummaryHandler().Handle(new GetTaxSummaryQuery(_februaryId), CancellationToken.None)).Value;
        Assert.Equal(195m, februarySummary.TotalOutputTax); // 150 + 45
        Assert.Equal(60m, februarySummary.TotalInputTax); // unchanged
        Assert.Equal(135m, februarySummary.NetTaxPayable);

        var allTransactions = (await ListTransactionsHandler().Handle(new ListTaxTransactionsQuery(null), CancellationToken.None)).Value;
        Assert.Equal(3, allTransactions.Count);

        var januaryOnlyTransactions = (await ListTransactionsHandler().Handle(new ListTaxTransactionsQuery(_januaryId), CancellationToken.None)).Value;
        Assert.Equal(2, januaryOnlyTransactions.Count);
    }

    [Fact]
    public async Task RecordTaxTransaction_InactiveTaxCode_ReturnsValidationError()
    {
        var taxCodeId = (await CreateTaxCodeHandler().Handle(
            new CreateTaxCodeCommand("VAT20", "Old VAT", 20m, new DateOnly(2026, 1, 1), null), CancellationToken.None)).Value;
        _fixture.DbContext.ChangeTracker.Clear();

        await SetActiveHandler().Handle(new SetTaxCodeActiveCommand(taxCodeId, false), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await RecordHandler().Handle(
            new RecordTaxTransactionCommand(taxCodeId, TaxDirection.Output, new DateOnly(2026, 1, 10), 1000m, _januaryId, _taxPayableId, _clearingAccountId, null),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("TaxTransaction.InvalidTaxCode", result.FirstError.Code);
    }

    [Fact]
    public async Task RecordTaxTransaction_BeforeTaxCodeEffectiveDate_ReturnsValidationError()
    {
        var taxCodeId = (await CreateTaxCodeHandler().Handle(
            new CreateTaxCodeCommand("VAT-FUTURE", "Future VAT", 10m, new DateOnly(2026, 6, 1), null), CancellationToken.None)).Value;
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await RecordHandler().Handle(
            new RecordTaxTransactionCommand(taxCodeId, TaxDirection.Output, new DateOnly(2026, 1, 10), 1000m, _januaryId, _taxPayableId, _clearingAccountId, null),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("TaxTransaction.TaxCodeNotEffective", result.FirstError.Code);
    }

    [Fact]
    public async Task RecordTaxTransaction_ZeroRatedTaxCode_ReturnsZeroTaxError()
    {
        var taxCodeId = (await CreateTaxCodeHandler().Handle(
            new CreateTaxCodeCommand("ZERO", "Zero Rated", 0m, new DateOnly(2026, 1, 1), null), CancellationToken.None)).Value;
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await RecordHandler().Handle(
            new RecordTaxTransactionCommand(taxCodeId, TaxDirection.Output, new DateOnly(2026, 1, 10), 1000m, _januaryId, _taxPayableId, _clearingAccountId, null),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("TaxTransaction.ZeroTax", result.FirstError.Code);
    }

    [Fact]
    public async Task CreateTaxCode_DuplicateCode_ReturnsConflict()
    {
        var command = new CreateTaxCodeCommand("VAT15", "Standard VAT", 15m, new DateOnly(2026, 1, 1), null);
        var first = await CreateTaxCodeHandler().Handle(command, CancellationToken.None);
        Assert.True(first.IsSuccess);

        var second = await CreateTaxCodeHandler().Handle(command with { Name = "Duplicate" }, CancellationToken.None);
        Assert.True(second.IsFailure);
        Assert.Equal("TaxCode.CodeTaken", second.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
