using GreenLand.Application.Features.Billing.CustomerPayments.Commands.RefundCustomerCredit;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.CustomerPayments;

public class RefundCustomerCreditCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _cashAccountId;
    private readonly Guid _advanceAccountId;
    private readonly Guid _fiscalPeriodId;
    private readonly Guid _advancePaymentId;

    public RefundCustomerCreditCommandHandlerTests()
    {
        var currency = Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true);
        var customer = Customer.Create("CUST1", "Acme Corp", null, 5000m, 30);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var fiscalPeriod = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var cash = Account.Create("1010", "Cash", AccountType.Asset, isPostingAccount: true);
        var advanceAccount = Account.Create("2200", "Customer Advances", AccountType.Liability, isPostingAccount: true);

        var advanceJournalEntry = JournalEntry.Create(id => $"JE-{id:N}", fiscalPeriod.Id, new DateOnly(2026, 1, 10), "Deposit", "CustomerAdvance", null);
        advanceJournalEntry.AddLine(JournalEntryLine.Create(cash.Id, 300m, 0m, currency.Code, 1m, 300m, 0m));
        advanceJournalEntry.AddLine(JournalEntryLine.Create(advanceAccount.Id, 0m, 300m, currency.Code, 1m, 0m, 300m));
        advanceJournalEntry.SubmitForApproval();
        advanceJournalEntry.Approve();
        advanceJournalEntry.Post(DateTimeOffset.UtcNow);

        var advancePayment = CustomerPayment.Create(
            id => $"RCPT-{id:N}"[..8], customer.Id, fiscalPeriod.Id, new DateOnly(2026, 1, 10),
            cash.Id, advanceJournalEntry.Id, "Deposit", unappliedAmount: 300m, advanceAccountId: advanceAccount.Id);

        _fixture.DbContext.Currencies.Add(currency);
        _fixture.DbContext.Customers.Add(customer);
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(fiscalPeriod);
        _fixture.DbContext.Accounts.AddRange(cash, advanceAccount);
        _fixture.DbContext.JournalEntries.Add(advanceJournalEntry);
        _fixture.DbContext.CustomerPayments.Add(advancePayment);
        _fixture.DbContext.SaveChanges();

        _cashAccountId = cash.Id;
        _advanceAccountId = advanceAccount.Id;
        _fiscalPeriodId = fiscalPeriod.Id;
        _advancePaymentId = advancePayment.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private RefundCustomerCreditCommandHandler CreateHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());

    [Fact]
    public async Task Handle_ValidRefund_ReducesRemainingCreditAndPostsBalancedJournalEntry()
    {
        var command = new RefundCustomerCreditCommand(_advancePaymentId, 120m, _cashAccountId, _fiscalPeriodId, new DateOnly(2026, 1, 25), null);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var payment = await _fixture.DbContext.CustomerPayments.Include(p => p.Refunds).FirstAsync(p => p.Id == _advancePaymentId);
        Assert.Equal(180m, payment.RemainingCredit);
        Assert.Single(payment.Refunds);

        var journalEntry = await _fixture.DbContext.JournalEntries.Include(e => e.Lines).FirstAsync(e => e.Id == result.Value);
        Assert.Equal(JournalEntryStatus.Posted, journalEntry.Status);
        Assert.Equal("CustomerRefund", journalEntry.SourceType);
        Assert.Equal(_advancePaymentId, journalEntry.SourceId);

        var advanceLine = journalEntry.Lines.Single(l => l.AccountId == _advanceAccountId);
        Assert.Equal(120m, advanceLine.DebitAmount);
        var cashLine = journalEntry.Lines.Single(l => l.AccountId == _cashAccountId);
        Assert.Equal(120m, cashLine.CreditAmount);
    }

    [Fact]
    public async Task Handle_ExceedingRemainingCredit_Fails()
    {
        var command = new RefundCustomerCreditCommand(_advancePaymentId, 301m, _cashAccountId, _fiscalPeriodId, new DateOnly(2026, 1, 25), null);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("CustomerRefund.ExceedsRemainingCredit", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_ExceedingWhatRemainsAfterPriorApplication_Fails()
    {
        var customerId = _fixture.DbContext.Customers.First().Id;
        var invoice = SalesInvoice.Create(
            id => $"INV-{id:N}", customerId, _fiscalPeriodId, new DateOnly(2026, 1, 15), _advanceAccountId, _advanceAccountId, 500m);
        invoice.MarkPosted(Guid.NewGuid());
        _fixture.DbContext.SalesInvoices.Add(invoice);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var applyCommand = new GreenLand.Application.Features.Billing.CustomerPayments.Commands.ApplyCustomerCredit.ApplyCustomerCreditCommand(
            _advancePaymentId, invoice.Id, 200m, _fiscalPeriodId, new DateOnly(2026, 1, 20), null);
        var applyHandler = new GreenLand.Application.Features.Billing.CustomerPayments.Commands.ApplyCustomerCredit.ApplyCustomerCreditCommandHandler(
            _fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());
        var applyResult = await applyHandler.Handle(applyCommand, CancellationToken.None);
        Assert.True(applyResult.IsSuccess);

        var command = new RefundCustomerCreditCommand(_advancePaymentId, 101m, _cashAccountId, _fiscalPeriodId, new DateOnly(2026, 1, 25), null);
        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("CustomerRefund.ExceedsRemainingCredit", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_ClosedFiscalPeriod_Fails()
    {
        var fiscalPeriod = await _fixture.DbContext.FiscalPeriods.FirstAsync(p => p.Id == _fiscalPeriodId);
        fiscalPeriod.Close();
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var command = new RefundCustomerCreditCommand(_advancePaymentId, 100m, _cashAccountId, _fiscalPeriodId, new DateOnly(2026, 1, 25), null);
        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("CustomerRefund.PeriodClosed", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
