using GreenLand.Application.Features.Billing.SupplierPayments.Commands.RecordSupplierAdvance;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.SupplierPayments;

public class RecordSupplierAdvanceCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _supplierId;
    private readonly Guid _cashAccountId;
    private readonly Guid _advanceAccountId;
    private readonly Guid _fiscalPeriodId;

    public RecordSupplierAdvanceCommandHandlerTests()
    {
        var currency = Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true);
        var supplier = Supplier.Create("SUP1", "Acme Supplies", null, 30);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var fiscalPeriod = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var cash = Account.Create("1010", "Cash", AccountType.Asset, isPostingAccount: true);
        var advance = Account.Create("1300", "Supplier Advances", AccountType.Asset, isPostingAccount: true);

        _fixture.DbContext.Currencies.Add(currency);
        _fixture.DbContext.BillingSuppliers.Add(supplier);
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(fiscalPeriod);
        _fixture.DbContext.Accounts.AddRange(cash, advance);
        _fixture.DbContext.SaveChanges();

        _supplierId = supplier.Id;
        _cashAccountId = cash.Id;
        _advanceAccountId = advance.Id;
        _fiscalPeriodId = fiscalPeriod.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private RecordSupplierAdvanceCommandHandler CreateHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());

    [Fact]
    public async Task Handle_ValidAdvance_RecordsPaymentWithNoAllocationsAndBalancedJournalEntry()
    {
        var command = new RecordSupplierAdvanceCommand(
            _supplierId, _fiscalPeriodId, new DateOnly(2026, 1, 20), _cashAccountId, _advanceAccountId, 200m, "Advance ahead of delivery");

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var payment = await _fixture.DbContext.SupplierPayments.Include(p => p.Allocations).FirstAsync(p => p.Id == result.Value);
        Assert.Equal(200m, payment.Amount);
        Assert.Equal(200m, payment.UnappliedAmount);
        Assert.Equal(200m, payment.RemainingCredit);
        Assert.Equal(_advanceAccountId, payment.AdvanceAccountId);
        Assert.Empty(payment.Allocations);

        var journalEntry = await _fixture.DbContext.JournalEntries.Include(e => e.Lines).FirstAsync(e => e.Id == payment.JournalEntryId);
        Assert.Equal(JournalEntryStatus.Posted, journalEntry.Status);
        Assert.Equal("SupplierAdvance", journalEntry.SourceType);
        Assert.Null(journalEntry.SourceId);
        Assert.Equal(2, journalEntry.Lines.Count);

        var advanceLine = journalEntry.Lines.Single(l => l.AccountId == _advanceAccountId);
        Assert.Equal(200m, advanceLine.DebitAmount);
        var cashLine = journalEntry.Lines.Single(l => l.AccountId == _cashAccountId);
        Assert.Equal(200m, cashLine.CreditAmount);
    }

    [Fact]
    public async Task Handle_SameCashAndAdvanceAccount_Fails()
    {
        var command = new RecordSupplierAdvanceCommand(
            _supplierId, _fiscalPeriodId, new DateOnly(2026, 1, 20), _cashAccountId, _cashAccountId, 200m, null);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("SupplierAdvance.SameAccount", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_ClosedFiscalPeriod_Fails()
    {
        var fiscalPeriod = await _fixture.DbContext.FiscalPeriods.FirstAsync(p => p.Id == _fiscalPeriodId);
        fiscalPeriod.Close();
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var command = new RecordSupplierAdvanceCommand(
            _supplierId, _fiscalPeriodId, new DateOnly(2026, 1, 20), _cashAccountId, _advanceAccountId, 200m, null);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("SupplierAdvance.PeriodClosed", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
