using GreenLand.Application.Features.Billing.PurchaseInvoices.Commands.CancelSupplierDebitNote;
using GreenLand.Application.Features.Billing.PurchaseInvoices.Commands.IssueSupplierDebitNote;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.PurchaseInvoices;

public class CancelSupplierDebitNoteCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _invoiceId;
    private readonly Guid _payableAccountId;
    private readonly Guid _expenseAccountId;
    private readonly Guid _fiscalPeriodId;

    public CancelSupplierDebitNoteCommandHandlerTests()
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

    private IssueSupplierDebitNoteCommandHandler CreateIssueHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());

    private CancelSupplierDebitNoteCommandHandler CreateCancelHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());

    private async Task<Guid> IssueDebitNoteAsync(decimal amount)
    {
        var result = await CreateIssueHandler().Handle(
            new IssueSupplierDebitNoteCommand(_invoiceId, amount, _fiscalPeriodId, new DateOnly(2026, 1, 20), null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        return result.Value;
    }

    [Fact]
    public async Task Handle_ValidDebitNote_ReversesJournalEntryAndRollsBackInvoiceToPosted()
    {
        var debitNoteId = await IssueDebitNoteAsync(80m);

        var result = await CreateCancelHandler().Handle(
            new CancelSupplierDebitNoteCommand(debitNoteId, _fiscalPeriodId, new DateOnly(2026, 1, 25), null), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var debitNote = await _fixture.DbContext.SupplierDebitNotes.FirstAsync(n => n.Id == debitNoteId);
        Assert.Equal(SupplierDebitNoteStatus.Cancelled, debitNote.Status);

        var invoice = await _fixture.DbContext.PurchaseInvoices.FirstAsync(i => i.Id == _invoiceId);
        Assert.Equal(PurchaseInvoiceStatus.Posted, invoice.Status);
        Assert.Equal(0m, invoice.AmountCredited);
        Assert.Equal(300m, invoice.Balance);

        var reversal = await _fixture.DbContext.JournalEntries.Include(e => e.Lines).FirstAsync(e => e.Id == result.Value);
        Assert.Equal(JournalEntryStatus.Posted, reversal.Status);

        var payableLine = reversal.Lines.Single(l => l.AccountId == _payableAccountId);
        Assert.Equal(80m, payableLine.CreditAmount);
        var expenseLine = reversal.Lines.Single(l => l.AccountId == _expenseAccountId);
        Assert.Equal(80m, expenseLine.DebitAmount);
    }

    [Fact]
    public async Task Handle_AlreadyCancelledDebitNote_Fails()
    {
        var debitNoteId = await IssueDebitNoteAsync(50m);
        await CreateCancelHandler().Handle(new CancelSupplierDebitNoteCommand(debitNoteId, _fiscalPeriodId, new DateOnly(2026, 1, 25), null), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateCancelHandler().Handle(
            new CancelSupplierDebitNoteCommand(debitNoteId, _fiscalPeriodId, new DateOnly(2026, 1, 26), null), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("SupplierDebitNote.AlreadyCancelled", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_ClosedFiscalPeriod_Fails()
    {
        var debitNoteId = await IssueDebitNoteAsync(50m);

        var fiscalPeriod = await _fixture.DbContext.FiscalPeriods.FirstAsync(p => p.Id == _fiscalPeriodId);
        fiscalPeriod.Close();
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateCancelHandler().Handle(
            new CancelSupplierDebitNoteCommand(debitNoteId, _fiscalPeriodId, new DateOnly(2026, 1, 25), null), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("SupplierDebitNote.PeriodClosed", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
