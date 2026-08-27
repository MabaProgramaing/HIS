using GreenLand.Application.Features.Billing.PurchaseInvoices.Commands.IssueSupplierDebitNote;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.PurchaseInvoices;

public class IssueSupplierDebitNoteCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _invoiceId;
    private readonly Guid _payableAccountId;
    private readonly Guid _expenseAccountId;
    private readonly Guid _fiscalPeriodId;

    public IssueSupplierDebitNoteCommandHandlerTests()
    {
        var currency = Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true);
        var supplier = Supplier.Create("SUP1", "Acme Supplies", null, 30);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var fiscalPeriod = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var payable = Account.Create("2100", "Accounts Payable", AccountType.Liability, isPostingAccount: true);
        var expense = Account.Create("5000", "Operating Expense", AccountType.Expense, isPostingAccount: true);

        var invoice = PurchaseInvoice.Create(id => $"PINV-{id:N}", supplier.Id, fiscalPeriod.Id, new DateOnly(2026, 1, 15), payable.Id, expense.Id, 300m);
        invoice.MarkPosted(Guid.NewGuid());

        _fixture.DbContext.Currencies.Add(currency);
        _fixture.DbContext.BillingSuppliers.Add(supplier);
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(fiscalPeriod);
        _fixture.DbContext.Accounts.AddRange(payable, expense);
        _fixture.DbContext.PurchaseInvoices.Add(invoice);
        _fixture.DbContext.SaveChanges();

        _invoiceId = invoice.Id;
        _payableAccountId = payable.Id;
        _expenseAccountId = expense.Id;
        _fiscalPeriodId = fiscalPeriod.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private IssueSupplierDebitNoteCommandHandler CreateHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());

    [Fact]
    public async Task Handle_ValidDebitNote_ReducesInvoiceBalanceAndPostsBalancedJournalEntry()
    {
        var command = new IssueSupplierDebitNoteCommand(_invoiceId, 80m, _fiscalPeriodId, new DateOnly(2026, 1, 25), "Damaged goods");

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var invoice = await _fixture.DbContext.PurchaseInvoices.FirstAsync(i => i.Id == _invoiceId);
        Assert.Equal(PurchaseInvoiceStatus.PartiallyPaid, invoice.Status);
        Assert.Equal(80m, invoice.AmountCredited);
        Assert.Equal(220m, invoice.Balance);

        var debitNote = await _fixture.DbContext.SupplierDebitNotes.FirstAsync(n => n.PurchaseInvoiceId == _invoiceId);
        Assert.Equal(80m, debitNote.Amount);
        Assert.Equal(invoice.SupplierId, debitNote.SupplierId);

        var journalEntry = await _fixture.DbContext.JournalEntries.Include(e => e.Lines).FirstAsync(e => e.Id == debitNote.JournalEntryId);
        Assert.Equal(JournalEntryStatus.Posted, journalEntry.Status);
        Assert.Equal("SupplierDebitNote", journalEntry.SourceType);

        var payableLine = journalEntry.Lines.Single(l => l.AccountId == _payableAccountId);
        Assert.Equal(80m, payableLine.DebitAmount);
        var expenseLine = journalEntry.Lines.Single(l => l.AccountId == _expenseAccountId);
        Assert.Equal(80m, expenseLine.CreditAmount);
    }

    [Fact]
    public async Task Handle_ExceedingInvoiceBalance_Fails()
    {
        var command = new IssueSupplierDebitNoteCommand(_invoiceId, 301m, _fiscalPeriodId, new DateOnly(2026, 1, 25), null);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("SupplierDebitNote.ExceedsBalance", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_ClosedFiscalPeriod_Fails()
    {
        var fiscalPeriod = await _fixture.DbContext.FiscalPeriods.FirstAsync(p => p.Id == _fiscalPeriodId);
        fiscalPeriod.Close();
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var command = new IssueSupplierDebitNoteCommand(_invoiceId, 50m, _fiscalPeriodId, new DateOnly(2026, 1, 25), null);
        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("SupplierDebitNote.PeriodClosed", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
