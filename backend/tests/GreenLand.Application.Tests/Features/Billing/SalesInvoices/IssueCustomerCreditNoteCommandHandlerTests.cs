using GreenLand.Application.Features.Billing.SalesInvoices.Commands.IssueCustomerCreditNote;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.SalesInvoices;

public class IssueCustomerCreditNoteCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _invoiceId;
    private readonly Guid _receivableAccountId;
    private readonly Guid _revenueAccountId;
    private readonly Guid _fiscalPeriodId;

    public IssueCustomerCreditNoteCommandHandlerTests()
    {
        var currency = Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true);
        var customer = Customer.Create("CUST1", "Acme Corp", null, 5000m, 30);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var fiscalPeriod = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var receivable = Account.Create("1200", "Accounts Receivable", AccountType.Asset, isPostingAccount: true);
        var revenue = Account.Create("4000", "Sales Revenue", AccountType.Revenue, isPostingAccount: true);

        var invoice = SalesInvoice.Create(id => $"INV-{id:N}", customer.Id, fiscalPeriod.Id, new DateOnly(2026, 1, 15), receivable.Id, revenue.Id, 500m);
        invoice.MarkPosted(Guid.NewGuid());

        _fixture.DbContext.Currencies.Add(currency);
        _fixture.DbContext.Customers.Add(customer);
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(fiscalPeriod);
        _fixture.DbContext.Accounts.AddRange(receivable, revenue);
        _fixture.DbContext.SalesInvoices.Add(invoice);
        _fixture.DbContext.SaveChanges();

        _invoiceId = invoice.Id;
        _receivableAccountId = receivable.Id;
        _revenueAccountId = revenue.Id;
        _fiscalPeriodId = fiscalPeriod.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private IssueCustomerCreditNoteCommandHandler CreateHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());

    [Fact]
    public async Task Handle_ValidCreditNote_ReducesInvoiceBalanceAndPostsBalancedJournalEntry()
    {
        var command = new IssueCustomerCreditNoteCommand(_invoiceId, 120m, _fiscalPeriodId, new DateOnly(2026, 1, 25), "Goodwill adjustment");

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var invoice = await _fixture.DbContext.SalesInvoices.FirstAsync(i => i.Id == _invoiceId);
        Assert.Equal(SalesInvoiceStatus.PartiallyPaid, invoice.Status);
        Assert.Equal(120m, invoice.AmountCredited);
        Assert.Equal(0m, invoice.AmountPaid);
        Assert.Equal(380m, invoice.Balance);

        var creditNote = await _fixture.DbContext.CustomerCreditNotes.FirstAsync(n => n.SalesInvoiceId == _invoiceId);
        Assert.Equal(120m, creditNote.Amount);
        Assert.Equal(invoice.CustomerId, creditNote.CustomerId);

        var journalEntry = await _fixture.DbContext.JournalEntries.Include(e => e.Lines).FirstAsync(e => e.Id == creditNote.JournalEntryId);
        Assert.Equal(JournalEntryStatus.Posted, journalEntry.Status);
        Assert.Equal("CustomerCreditNote", journalEntry.SourceType);
        Assert.Equal(_invoiceId, journalEntry.SourceId);

        var revenueLine = journalEntry.Lines.Single(l => l.AccountId == _revenueAccountId);
        Assert.Equal(120m, revenueLine.DebitAmount);
        var receivableLine = journalEntry.Lines.Single(l => l.AccountId == _receivableAccountId);
        Assert.Equal(120m, receivableLine.CreditAmount);
    }

    [Fact]
    public async Task Handle_ExceedingInvoiceBalance_Fails()
    {
        var command = new IssueCustomerCreditNoteCommand(_invoiceId, 501m, _fiscalPeriodId, new DateOnly(2026, 1, 25), null);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("CustomerCreditNote.ExceedsBalance", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_ClosedFiscalPeriod_Fails()
    {
        var fiscalPeriod = await _fixture.DbContext.FiscalPeriods.FirstAsync(p => p.Id == _fiscalPeriodId);
        fiscalPeriod.Close();
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var command = new IssueCustomerCreditNoteCommand(_invoiceId, 100m, _fiscalPeriodId, new DateOnly(2026, 1, 25), null);
        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("CustomerCreditNote.PeriodClosed", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_NonExistentInvoice_Fails()
    {
        var command = new IssueCustomerCreditNoteCommand(Guid.NewGuid(), 100m, _fiscalPeriodId, new DateOnly(2026, 1, 25), null);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("CustomerCreditNote.NotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
