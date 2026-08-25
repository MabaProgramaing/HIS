using GreenLand.Application.Features.Billing.CustomerPayments.Commands.RecordCustomerPayment;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.CustomerPayments;

public class RecordCustomerPaymentCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _postedInvoiceId;
    private readonly Guid _cashAccountId;
    private readonly Guid _receivableAccountId;
    private readonly Guid _fiscalPeriodId;

    public RecordCustomerPaymentCommandHandlerTests()
    {
        var currency = Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true);
        var customer = Customer.Create("CUST1", "Acme Corp", null, 5000m, 30);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var fiscalPeriod = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var receivable = Account.Create("1200", "Accounts Receivable", AccountType.Asset, isPostingAccount: true);
        var revenue = Account.Create("4000", "Sales Revenue", AccountType.Revenue, isPostingAccount: true);
        var cash = Account.Create("1010", "Cash", AccountType.Asset, isPostingAccount: true);

        var invoice = SalesInvoice.Create(
            id => $"INV-{id:N}"[..8], customer.Id, fiscalPeriod.Id, new DateOnly(2026, 1, 15), receivable.Id, revenue.Id, 500m);
        invoice.MarkPosted(Guid.NewGuid());

        _fixture.DbContext.Currencies.Add(currency);
        _fixture.DbContext.Customers.Add(customer);
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(fiscalPeriod);
        _fixture.DbContext.Accounts.AddRange(receivable, revenue, cash);
        _fixture.DbContext.SalesInvoices.Add(invoice);
        _fixture.DbContext.SaveChanges();

        _postedInvoiceId = invoice.Id;
        _cashAccountId = cash.Id;
        _receivableAccountId = receivable.Id;
        _fiscalPeriodId = fiscalPeriod.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private RecordCustomerPaymentCommandHandler CreateHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());

    [Fact]
    public async Task Handle_FullAmount_RecordsPaymentAndMarksInvoicePaid()
    {
        var command = new RecordCustomerPaymentCommand(_postedInvoiceId, 500m, new DateOnly(2026, 1, 20), _cashAccountId, "Full settlement");

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var invoice = await _fixture.DbContext.SalesInvoices.FirstAsync(i => i.Id == _postedInvoiceId);
        Assert.Equal(SalesInvoiceStatus.Paid, invoice.Status);
        Assert.Equal(500m, invoice.AmountPaid);
        Assert.Equal(0m, invoice.Balance);

        var payment = await _fixture.DbContext.CustomerPayments.FirstAsync(p => p.Id == result.Value);
        Assert.Equal(500m, payment.Amount);

        var journalEntry = await _fixture.DbContext.JournalEntries
            .Include(e => e.Lines)
            .FirstAsync(e => e.Id == payment.JournalEntryId);

        Assert.Equal(JournalEntryStatus.Posted, journalEntry.Status);
        Assert.Equal("CustomerPayment", journalEntry.SourceType);
        Assert.Equal(_postedInvoiceId, journalEntry.SourceId);

        var cashLine = journalEntry.Lines.Single(l => l.AccountId == _cashAccountId);
        var receivableLine = journalEntry.Lines.Single(l => l.AccountId == _receivableAccountId);
        Assert.Equal(500m, cashLine.DebitAmount);
        Assert.Equal(500m, receivableLine.CreditAmount);
    }

    [Fact]
    public async Task Handle_PartialAmount_MarksInvoicePartiallyPaidAndAllowsAnotherPayment()
    {
        var first = await CreateHandler().Handle(new RecordCustomerPaymentCommand(_postedInvoiceId, 200m, new DateOnly(2026, 1, 20), _cashAccountId, null), CancellationToken.None);
        Assert.True(first.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var afterFirst = await _fixture.DbContext.SalesInvoices.FirstAsync(i => i.Id == _postedInvoiceId);
        Assert.Equal(SalesInvoiceStatus.PartiallyPaid, afterFirst.Status);
        Assert.Equal(300m, afterFirst.Balance);

        var second = await CreateHandler().Handle(new RecordCustomerPaymentCommand(_postedInvoiceId, 300m, new DateOnly(2026, 1, 25), _cashAccountId, null), CancellationToken.None);
        Assert.True(second.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var afterSecond = await _fixture.DbContext.SalesInvoices.FirstAsync(i => i.Id == _postedInvoiceId);
        Assert.Equal(SalesInvoiceStatus.Paid, afterSecond.Status);
        Assert.Equal(0m, afterSecond.Balance);

        Assert.Equal(2, await _fixture.DbContext.CustomerPayments.CountAsync(p => p.SalesInvoiceId == _postedInvoiceId));
    }

    [Fact]
    public async Task Handle_AmountExceedingBalance_Fails()
    {
        var result = await CreateHandler().Handle(new RecordCustomerPaymentCommand(_postedInvoiceId, 600m, new DateOnly(2026, 1, 20), _cashAccountId, null), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("CustomerPayment.ExceedsBalance", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_AlreadyPaidInvoice_Fails()
    {
        await CreateHandler().Handle(new RecordCustomerPaymentCommand(_postedInvoiceId, 500m, new DateOnly(2026, 1, 20), _cashAccountId, null), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new RecordCustomerPaymentCommand(_postedInvoiceId, 1m, new DateOnly(2026, 1, 21), _cashAccountId, null), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("CustomerPayment.InvoiceNotPosted", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_ClosedFiscalPeriod_Fails()
    {
        var fiscalPeriod = await _fixture.DbContext.FiscalPeriods.FirstAsync(p => p.Id == _fiscalPeriodId);
        fiscalPeriod.Close();
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new RecordCustomerPaymentCommand(_postedInvoiceId, 500m, new DateOnly(2026, 1, 20), _cashAccountId, null), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("CustomerPayment.PeriodClosed", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
