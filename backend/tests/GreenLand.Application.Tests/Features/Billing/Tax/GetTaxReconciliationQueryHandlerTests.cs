using GreenLand.Application.Features.Billing.Tax.Commands.CreateTaxCode;
using GreenLand.Application.Features.Billing.Tax.Commands.RecordTaxTransaction;
using GreenLand.Application.Features.Billing.Tax.Queries.GetTaxReconciliation;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Tests.Features.Billing.Tax;

public class GetTaxReconciliationQueryHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _januaryId;
    private readonly Guid _taxPayableId;
    private readonly Guid _taxReceivableId;
    private readonly Guid _cashId;
    private readonly Guid _taxCodeId;

    public GetTaxReconciliationQueryHandlerTests()
    {
        var currency = Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var january = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var taxPayable = Account.Create("2300", "VAT Payable", AccountType.Liability, isPostingAccount: true);
        var taxReceivable = Account.Create("1400", "VAT Receivable", AccountType.Asset, isPostingAccount: true);
        var cash = Account.Create("1010", "Cash", AccountType.Asset, isPostingAccount: true);

        _fixture.DbContext.Currencies.Add(currency);
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(january);
        _fixture.DbContext.Accounts.AddRange(taxPayable, taxReceivable, cash);
        _fixture.DbContext.SaveChanges();

        _januaryId = january.Id;
        _taxPayableId = taxPayable.Id;
        _taxReceivableId = taxReceivable.Id;
        _cashId = cash.Id;

        var taxCode = TaxCode.Create("VAT15", "Standard VAT", 15m, new DateOnly(2026, 1, 1), null);
        _fixture.DbContext.TaxCodes.Add(taxCode);
        _fixture.DbContext.SaveChanges();
        _taxCodeId = taxCode.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private RecordTaxTransactionCommandHandler RecordHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());
    private GetTaxReconciliationQueryHandler CreateHandler() => new(_fixture.DbContext);

    [Fact]
    public async Task Handle_OutputAndInputTaxTransactions_SubledgerMatchesGlWithNoDifference()
    {
        await RecordHandler().Handle(
            new RecordTaxTransactionCommand(_taxCodeId, TaxDirection.Output, new DateOnly(2026, 1, 10), 1000m, _januaryId, _taxPayableId, _cashId, null),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        await RecordHandler().Handle(
            new RecordTaxTransactionCommand(_taxCodeId, TaxDirection.Input, new DateOnly(2026, 1, 20), 400m, _januaryId, _taxReceivableId, _cashId, null),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new GetTaxReconciliationQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Lines.Count);

        var payableLine = result.Value.Lines.Single(l => l.AccountId == _taxPayableId);
        Assert.Equal(-150m, payableLine.SubledgerBalance); // Output tax credits the liability -- a negative debit-normal net.
        Assert.Equal(-150m, payableLine.GlBalance);
        Assert.Equal(0m, payableLine.Difference);

        var receivableLine = result.Value.Lines.Single(l => l.AccountId == _taxReceivableId);
        Assert.Equal(60m, receivableLine.SubledgerBalance); // Input tax debits the asset.
        Assert.Equal(60m, receivableLine.GlBalance);
        Assert.Equal(0m, receivableLine.Difference);

        Assert.Equal(0m, result.Value.TotalDifference);
    }

    [Fact]
    public async Task Handle_ManualJournalEntryBypassingTaxModule_ExposesRealDifference()
    {
        await RecordHandler().Handle(
            new RecordTaxTransactionCommand(_taxCodeId, TaxDirection.Output, new DateOnly(2026, 1, 10), 1000m, _januaryId, _taxPayableId, _cashId, null),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        // A manual entry that touches VAT Payable directly, bypassing RecordTaxTransactionCommand --
        // exactly the kind of drift Tax Reconciliation exists to catch.
        var manualEntry = JournalEntry.Create(id => $"JE-{id:N}", _januaryId, new DateOnly(2026, 1, 15));
        manualEntry.AddLine(JournalEntryLine.Create(_taxPayableId, 20m, 0m, "USD", 1m, 20m, 0m));
        manualEntry.AddLine(JournalEntryLine.Create(_cashId, 0m, 20m, "USD", 1m, 0m, 20m));
        manualEntry.SubmitForApproval();
        manualEntry.Approve();
        manualEntry.Post(DateTimeOffset.UtcNow);
        _fixture.DbContext.JournalEntries.Add(manualEntry);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new GetTaxReconciliationQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var payableLine = result.Value.Lines.Single(l => l.AccountId == _taxPayableId);
        Assert.Equal(-150m, payableLine.SubledgerBalance);
        Assert.Equal(-130m, payableLine.GlBalance); // -150 credit from the tax transaction + 20 debit from the manual entry.
        Assert.Equal(-20m, payableLine.Difference);
    }

    public void Dispose() => _fixture.Dispose();
}
