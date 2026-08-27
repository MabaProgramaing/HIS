using GreenLand.Application.Features.Billing.CustomerPayments.Commands.RecordCustomerAdvance;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.CustomerPayments;

public class RecordCustomerAdvanceCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _customerId;
    private readonly Guid _cashAccountId;
    private readonly Guid _advanceAccountId;
    private readonly Guid _fiscalPeriodId;

    public RecordCustomerAdvanceCommandHandlerTests()
    {
        var currency = Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true);
        var customer = Customer.Create("CUST1", "Acme Corp", null, 5000m, 30);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var fiscalPeriod = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var cash = Account.Create("1010", "Cash", AccountType.Asset, isPostingAccount: true);
        var advance = Account.Create("2200", "Customer Advances", AccountType.Liability, isPostingAccount: true);

        _fixture.DbContext.Currencies.Add(currency);
        _fixture.DbContext.Customers.Add(customer);
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(fiscalPeriod);
        _fixture.DbContext.Accounts.AddRange(cash, advance);
        _fixture.DbContext.SaveChanges();

        _customerId = customer.Id;
        _cashAccountId = cash.Id;
        _advanceAccountId = advance.Id;
        _fiscalPeriodId = fiscalPeriod.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private RecordCustomerAdvanceCommandHandler CreateHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());

    [Fact]
    public async Task Handle_ValidAdvance_RecordsPaymentWithNoAllocationsAndBalancedJournalEntry()
    {
        var command = new RecordCustomerAdvanceCommand(
            _customerId, _fiscalPeriodId, new DateOnly(2026, 1, 20), _cashAccountId, _advanceAccountId, 300m, "Deposit ahead of order");

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var payment = await _fixture.DbContext.CustomerPayments.Include(p => p.Allocations).FirstAsync(p => p.Id == result.Value);
        Assert.Equal(300m, payment.Amount);
        Assert.Equal(300m, payment.UnappliedAmount);
        Assert.Equal(300m, payment.RemainingCredit);
        Assert.Equal(_advanceAccountId, payment.AdvanceAccountId);
        Assert.Empty(payment.Allocations);

        var journalEntry = await _fixture.DbContext.JournalEntries.Include(e => e.Lines).FirstAsync(e => e.Id == payment.JournalEntryId);
        Assert.Equal(JournalEntryStatus.Posted, journalEntry.Status);
        Assert.Equal("CustomerAdvance", journalEntry.SourceType);
        Assert.Null(journalEntry.SourceId);
        Assert.Equal(2, journalEntry.Lines.Count);

        var cashLine = journalEntry.Lines.Single(l => l.AccountId == _cashAccountId);
        Assert.Equal(300m, cashLine.DebitAmount);
        var advanceLine = journalEntry.Lines.Single(l => l.AccountId == _advanceAccountId);
        Assert.Equal(300m, advanceLine.CreditAmount);
    }

    [Fact]
    public async Task Handle_SameCashAndAdvanceAccount_Fails()
    {
        var command = new RecordCustomerAdvanceCommand(
            _customerId, _fiscalPeriodId, new DateOnly(2026, 1, 20), _cashAccountId, _cashAccountId, 300m, null);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("CustomerAdvance.SameAccount", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_ClosedFiscalPeriod_Fails()
    {
        var fiscalPeriod = await _fixture.DbContext.FiscalPeriods.FirstAsync(p => p.Id == _fiscalPeriodId);
        fiscalPeriod.Close();
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var command = new RecordCustomerAdvanceCommand(
            _customerId, _fiscalPeriodId, new DateOnly(2026, 1, 20), _cashAccountId, _advanceAccountId, 300m, null);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("CustomerAdvance.PeriodClosed", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_InactiveCustomer_Fails()
    {
        var customer = await _fixture.DbContext.Customers.FirstAsync(c => c.Id == _customerId);
        customer.Deactivate();
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var command = new RecordCustomerAdvanceCommand(
            _customerId, _fiscalPeriodId, new DateOnly(2026, 1, 20), _cashAccountId, _advanceAccountId, 300m, null);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("CustomerAdvance.InactiveCustomer", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
