using GreenLand.Application.Features.Billing.SalesInvoices.Commands.CancelCustomerCreditNote;
using GreenLand.Application.Features.Billing.SalesInvoices.Commands.IssueCustomerCreditNote;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.SalesInvoices;

public class CancelCustomerCreditNoteCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _invoiceId;
    private readonly Guid _receivableAccountId;
    private readonly Guid _revenueAccountId;
    private readonly Guid _fiscalPeriodId;

    public CancelCustomerCreditNoteCommandHandlerTests()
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

    private IssueCustomerCreditNoteCommandHandler CreateIssueHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());

    private CancelCustomerCreditNoteCommandHandler CreateCancelHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());

    private async Task<Guid> IssueCreditNoteAsync(decimal amount)
    {
        var result = await CreateIssueHandler().Handle(
            new IssueCustomerCreditNoteCommand(_invoiceId, amount, _fiscalPeriodId, new DateOnly(2026, 1, 20), null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        return result.Value;
    }

    [Fact]
    public async Task Handle_ValidCreditNote_ReversesJournalEntryAndRollsBackInvoiceToPosted()
    {
        var creditNoteId = await IssueCreditNoteAsync(120m);

        var result = await CreateCancelHandler().Handle(
            new CancelCustomerCreditNoteCommand(creditNoteId, _fiscalPeriodId, new DateOnly(2026, 1, 25), null), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var creditNote = await _fixture.DbContext.CustomerCreditNotes.FirstAsync(n => n.Id == creditNoteId);
        Assert.Equal(CustomerCreditNoteStatus.Cancelled, creditNote.Status);

        var invoice = await _fixture.DbContext.SalesInvoices.FirstAsync(i => i.Id == _invoiceId);
        Assert.Equal(SalesInvoiceStatus.Posted, invoice.Status);
        Assert.Equal(0m, invoice.AmountCredited);
        Assert.Equal(500m, invoice.Balance);

        var reversal = await _fixture.DbContext.JournalEntries.Include(e => e.Lines).FirstAsync(e => e.Id == result.Value);
        Assert.Equal(JournalEntryStatus.Posted, reversal.Status);

        var revenueLine = reversal.Lines.Single(l => l.AccountId == _revenueAccountId);
        Assert.Equal(120m, revenueLine.CreditAmount);
        var receivableLine = reversal.Lines.Single(l => l.AccountId == _receivableAccountId);
        Assert.Equal(120m, receivableLine.DebitAmount);
    }

    [Fact]
    public async Task Handle_AlreadyCancelledCreditNote_Fails()
    {
        var creditNoteId = await IssueCreditNoteAsync(50m);
        await CreateCancelHandler().Handle(new CancelCustomerCreditNoteCommand(creditNoteId, _fiscalPeriodId, new DateOnly(2026, 1, 25), null), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateCancelHandler().Handle(
            new CancelCustomerCreditNoteCommand(creditNoteId, _fiscalPeriodId, new DateOnly(2026, 1, 26), null), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("CustomerCreditNote.AlreadyCancelled", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_NonExistentCreditNote_Fails()
    {
        var result = await CreateCancelHandler().Handle(
            new CancelCustomerCreditNoteCommand(Guid.NewGuid(), _fiscalPeriodId, new DateOnly(2026, 1, 25), null), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("CustomerCreditNote.NotFound", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_ClosedFiscalPeriod_Fails()
    {
        var creditNoteId = await IssueCreditNoteAsync(50m);

        var fiscalPeriod = await _fixture.DbContext.FiscalPeriods.FirstAsync(p => p.Id == _fiscalPeriodId);
        fiscalPeriod.Close();
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateCancelHandler().Handle(
            new CancelCustomerCreditNoteCommand(creditNoteId, _fiscalPeriodId, new DateOnly(2026, 1, 25), null), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("CustomerCreditNote.PeriodClosed", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
