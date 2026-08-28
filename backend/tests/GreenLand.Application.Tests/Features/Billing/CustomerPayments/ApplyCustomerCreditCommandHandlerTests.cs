using GreenLand.Application.Features.Billing.CustomerPayments.Commands.ApplyCustomerCredit;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.CustomerPayments;

public class ApplyCustomerCreditCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _customerId;
    private readonly Guid _invoiceId;
    private readonly Guid _otherCustomerInvoiceId;
    private readonly Guid _receivableAccountId;
    private readonly Guid _advanceAccountId;
    private readonly Guid _fiscalPeriodId;
    private readonly Guid _advancePaymentId;

    public ApplyCustomerCreditCommandHandlerTests()
    {
        var currency = Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true);
        var customer = Customer.Create("CUST1", "Acme Corp", null, 5000m, 30);
        var otherCustomer = Customer.Create("CUST2", "Other Corp", null, 5000m, 30);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var fiscalPeriod = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var receivable = Account.Create("1200", "Accounts Receivable", AccountType.Asset, isPostingAccount: true);
        var revenue = Account.Create("4000", "Sales Revenue", AccountType.Revenue, isPostingAccount: true);
        var cash = Account.Create("1010", "Cash", AccountType.Asset, isPostingAccount: true);
        var advanceAccount = Account.Create("2200", "Customer Advances", AccountType.Liability, isPostingAccount: true);

        var invoice = SalesInvoice.Create(
            id => $"INV-{id:N}", customer.Id, fiscalPeriod.Id, new DateOnly(2026, 1, 15), receivable.Id, revenue.Id, 500m);
        invoice.MarkPosted(Guid.NewGuid());

        var otherCustomerInvoice = SalesInvoice.Create(
            id => $"INV-{id:N}", otherCustomer.Id, fiscalPeriod.Id, new DateOnly(2026, 1, 15), receivable.Id, revenue.Id, 500m);
        otherCustomerInvoice.MarkPosted(Guid.NewGuid());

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
        _fixture.DbContext.Customers.AddRange(customer, otherCustomer);
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(fiscalPeriod);
        _fixture.DbContext.Accounts.AddRange(receivable, revenue, cash, advanceAccount);
        _fixture.DbContext.SalesInvoices.AddRange(invoice, otherCustomerInvoice);
        _fixture.DbContext.JournalEntries.Add(advanceJournalEntry);
        _fixture.DbContext.CustomerPayments.Add(advancePayment);
        _fixture.DbContext.SaveChanges();

        _customerId = customer.Id;
        _invoiceId = invoice.Id;
        _otherCustomerInvoiceId = otherCustomerInvoice.Id;
        _receivableAccountId = receivable.Id;
        _advanceAccountId = advanceAccount.Id;
        _fiscalPeriodId = fiscalPeriod.Id;
        _advancePaymentId = advancePayment.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private ApplyCustomerCreditCommandHandler CreateHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());

    [Fact]
    public async Task Handle_ValidApplication_ReducesInvoiceBalanceAndPostsBalancedJournalEntry()
    {
        var command = new ApplyCustomerCreditCommand(_advancePaymentId, _invoiceId, 120m, _fiscalPeriodId, new DateOnly(2026, 1, 25), null);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var invoice = await _fixture.DbContext.SalesInvoices.FirstAsync(i => i.Id == _invoiceId);
        Assert.Equal(SalesInvoiceStatus.PartiallyPaid, invoice.Status);
        Assert.Equal(120m, invoice.AmountPaid);

        var payment = await _fixture.DbContext.CustomerPayments.Include(p => p.CreditApplications).FirstAsync(p => p.Id == _advancePaymentId);
        Assert.Equal(180m, payment.RemainingCredit);
        Assert.Single(payment.CreditApplications);

        var journalEntry = await _fixture.DbContext.JournalEntries.Include(e => e.Lines).FirstAsync(e => e.Id == result.Value);
        Assert.Equal(JournalEntryStatus.Posted, journalEntry.Status);
        Assert.Equal("CustomerCreditApplication", journalEntry.SourceType);
        Assert.Equal(_invoiceId, journalEntry.SourceId);

        var advanceLine = journalEntry.Lines.Single(l => l.AccountId == _advanceAccountId);
        Assert.Equal(120m, advanceLine.DebitAmount);
        var receivableLine = journalEntry.Lines.Single(l => l.AccountId == _receivableAccountId);
        Assert.Equal(120m, receivableLine.CreditAmount);
    }

    [Fact]
    public async Task Handle_ExceedingRemainingCredit_Fails()
    {
        var command = new ApplyCustomerCreditCommand(_advancePaymentId, _invoiceId, 301m, _fiscalPeriodId, new DateOnly(2026, 1, 25), null);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("CustomerCredit.ExceedsRemainingCredit", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_InvoiceBelongsToDifferentCustomer_Fails()
    {
        var command = new ApplyCustomerCreditCommand(_advancePaymentId, _otherCustomerInvoiceId, 50m, _fiscalPeriodId, new DateOnly(2026, 1, 25), null);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("CustomerCredit.InvoiceCustomerMismatch", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_AmountWithinCreditButExceedingInvoiceBalance_Fails()
    {
        // The invoice's own balance (50) is smaller than the payment's remaining credit (300),
        // so this exercises the invoice-balance guard specifically, not the credit guard.
        var smallInvoice = SalesInvoice.Create(
            id => $"INV-{id:N}", _customerId, _fiscalPeriodId, new DateOnly(2026, 1, 15), _receivableAccountId, _receivableAccountId, 50m);
        smallInvoice.MarkPosted(Guid.NewGuid());
        _fixture.DbContext.SalesInvoices.Add(smallInvoice);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var command = new ApplyCustomerCreditCommand(_advancePaymentId, smallInvoice.Id, 51m, _fiscalPeriodId, new DateOnly(2026, 1, 25), null);
        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("CustomerCredit.ExceedsBalance", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_ClosedFiscalPeriod_Fails()
    {
        var fiscalPeriod = await _fixture.DbContext.FiscalPeriods.FirstAsync(p => p.Id == _fiscalPeriodId);
        fiscalPeriod.Close();
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var command = new ApplyCustomerCreditCommand(_advancePaymentId, _invoiceId, 100m, _fiscalPeriodId, new DateOnly(2026, 1, 25), null);
        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("CustomerCredit.PeriodClosed", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
