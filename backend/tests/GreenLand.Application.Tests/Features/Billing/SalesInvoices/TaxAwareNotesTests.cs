using GreenLand.Application.Features.Billing.PurchaseInvoices.Commands.IssueSupplierDebitNote;
using GreenLand.Application.Features.Billing.PurchaseInvoices.Commands.PostPurchaseInvoice;
using GreenLand.Application.Features.Billing.SalesInvoices.Commands.CancelCustomerCreditNote;
using GreenLand.Application.Features.Billing.SalesInvoices.Commands.IssueCustomerCreditNote;
using GreenLand.Application.Features.Billing.SalesInvoices.Commands.PostSalesInvoice;
using GreenLand.Application.Features.Billing.Tax.Queries.GetTaxReconciliation;
using GreenLand.Application.Features.Billing.Tax.Queries.GetTaxSummary;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.SalesInvoices;

/// <summary>Credit and debit notes take back revenue/expense and tax in proportion (spec §11, §81), and
/// zero-rated lines are recorded so they can be reported.</summary>
public class TaxAwareNotesTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _fiscalPeriodId;
    private readonly Guid _receivableId;
    private readonly Guid _revenueId;
    private readonly Guid _labRevenueId;
    private readonly Guid _outputTaxId;
    private readonly Guid _payableId;
    private readonly Guid _expenseId;
    private readonly Guid _inputTaxId;
    private readonly Guid _vatId;
    private readonly Guid _zeroId;
    private readonly Guid _customerId;
    private readonly Guid _supplierId;

    public TaxAwareNotesTests()
    {
        var currency = Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true);
        var customer = Customer.Create("CUST1", "Acme Corp", null, 50000m, 30);
        var supplier = Supplier.Create("SUP1", "Acme Supplies", null, 30);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var fiscalPeriod = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var receivable = Account.Create("1200", "Accounts Receivable", AccountType.Asset, isPostingAccount: true);
        var revenue = Account.Create("4000", "Sales Revenue", AccountType.Revenue, isPostingAccount: true);
        var labRevenue = Account.Create("4100", "Lab Revenue", AccountType.Revenue, isPostingAccount: true);
        var outputTax = Account.Create("2300", "VAT Payable", AccountType.Liability, isPostingAccount: true);
        var payable = Account.Create("2100", "Accounts Payable", AccountType.Liability, isPostingAccount: true);
        var expense = Account.Create("5000", "Operating Expense", AccountType.Expense, isPostingAccount: true);
        var inputTax = Account.Create("1400", "VAT Receivable", AccountType.Asset, isPostingAccount: true);
        var vat = TaxCode.Create("VAT15", "Standard VAT", 15m, new DateOnly(2026, 1, 1), null);
        var zero = TaxCode.Create("ZR", "Zero Rated", 0m, new DateOnly(2026, 1, 1), null);

        _fixture.DbContext.Currencies.Add(currency);
        _fixture.DbContext.Customers.Add(customer);
        _fixture.DbContext.BillingSuppliers.Add(supplier);
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(fiscalPeriod);
        _fixture.DbContext.Accounts.AddRange(receivable, revenue, labRevenue, outputTax, payable, expense, inputTax);
        _fixture.DbContext.TaxCodes.AddRange(vat, zero);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _fiscalPeriodId = fiscalPeriod.Id;
        _receivableId = receivable.Id;
        _revenueId = revenue.Id;
        _labRevenueId = labRevenue.Id;
        _outputTaxId = outputTax.Id;
        _payableId = payable.Id;
        _expenseId = expense.Id;
        _inputTaxId = inputTax.Id;
        _vatId = vat.Id;
        _zeroId = zero.Id;
        _customerId = customer.Id;
        _supplierId = supplier.Id;
    }

    private static readonly DateOnly Date = new(2026, 1, 20);

    /// <summary>300 net at 15% (tax 45) to Sales Revenue plus 100 zero-rated to Lab Revenue: 445 in total.</summary>
    private async Task<Guid> PostSalesInvoiceAsync()
    {
        var invoice = SalesInvoice.Create(id => $"INV-{id:N}"[..10], _customerId, _fiscalPeriodId, Date, _receivableId, _revenueId, _outputTaxId);
        invoice.SetLines(
        [
            new InvoiceLineDraft(null, "Consultation", 2m, 150m) { Tax = InvoiceLineTax.ForCode(_vatId, 15m) },
            new InvoiceLineDraft(null, "Export lab panel", 1m, 100m) { AccountId = _labRevenueId, Tax = InvoiceLineTax.ForCode(_zeroId, 0m) },
        ]);
        _fixture.DbContext.SalesInvoices.Add(invoice);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var posted = await new PostSalesInvoiceCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider(), new FakeCurrentUserService())
            .Handle(new PostSalesInvoiceCommand(invoice.Id), CancellationToken.None);
        Assert.True(posted.IsSuccess, posted.IsFailure ? posted.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();
        return invoice.Id;
    }

    private async Task<Guid> IssueCreditNoteAsync(Guid invoiceId, decimal amount)
    {
        var result = await new IssueCustomerCreditNoteCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider())
            .Handle(new IssueCustomerCreditNoteCommand(invoiceId, amount, _fiscalPeriodId, Date, null), CancellationToken.None);
        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();
        return result.Value;
    }

    private async Task<GreenLand.Application.Features.Billing.Tax.DTOs.TaxSummaryDto> SummaryAsync() =>
        (await new GetTaxSummaryQueryHandler(_fixture.DbContext).Handle(new GetTaxSummaryQuery(_fiscalPeriodId), CancellationToken.None)).Value;

    [Fact]
    public async Task PostingAnInvoice_RecordsTheZeroRatedLineForReporting()
    {
        await PostSalesInvoiceAsync();

        var zeroRated = await _fixture.DbContext.TaxTransactions.AsNoTracking().SingleAsync(t => t.TaxCodeId == _zeroId);
        Assert.Equal(100m, zeroRated.TaxableAmount);
        Assert.Equal(0m, zeroRated.TaxAmount);
        Assert.Equal(2, zeroRated.SourceLineNumber);

        var summary = await SummaryAsync();
        Assert.Equal(45m, summary.TotalOutputTax);
        Assert.Equal(400m, summary.TotalOutputTaxable);
        Assert.Equal(100m, summary.ZeroRatedOutputTaxable);
    }

    [Fact]
    public async Task PartialCreditNote_ReversesRevenueAndTaxInProportion()
    {
        var invoiceId = await PostSalesInvoiceAsync();

        var creditNoteId = await IssueCreditNoteAsync(invoiceId, 222.5m);

        var creditNote = await _fixture.DbContext.CustomerCreditNotes.AsNoTracking().SingleAsync(n => n.Id == creditNoteId);
        Assert.Equal(22.5m, creditNote.TaxAmount);

        var entry = await _fixture.DbContext.JournalEntries.AsNoTracking().Include(e => e.Lines).SingleAsync(e => e.Id == creditNote.JournalEntryId);
        Assert.Equal(entry.Lines.Sum(l => l.DebitAmount), entry.Lines.Sum(l => l.CreditAmount));
        Assert.Equal(150m, entry.Lines.Single(l => l.AccountId == _revenueId).DebitAmount);
        Assert.Equal(50m, entry.Lines.Single(l => l.AccountId == _labRevenueId).DebitAmount);
        Assert.Equal(22.5m, entry.Lines.Single(l => l.AccountId == _outputTaxId).DebitAmount);
        Assert.Equal(222.5m, entry.Lines.Single(l => l.AccountId == _receivableId).CreditAmount);

        var reversals = await _fixture.DbContext.TaxTransactions.AsNoTracking().Where(t => t.JournalEntryId == entry.Id).ToListAsync();
        Assert.Equal(2, reversals.Count);
        Assert.All(reversals, r => Assert.True(r.IsReversal));
        Assert.Equal(-22.5m, reversals.Single(r => r.TaxCodeId == _vatId).TaxAmount);
        Assert.Equal(-50m, reversals.Single(r => r.TaxCodeId == _zeroId).TaxableAmount);

        var summary = await SummaryAsync();
        Assert.Equal(22.5m, summary.TotalOutputTax);
        Assert.Equal(50m, summary.ZeroRatedOutputTaxable);

        var reconciliation = (await new GetTaxReconciliationQueryHandler(_fixture.DbContext)
            .Handle(new GetTaxReconciliationQuery(), CancellationToken.None)).Value;
        Assert.Equal(0m, reconciliation.TotalDifference);
    }

    [Fact]
    public async Task CreditNotesForTheWholeInvoice_TakeBackExactlyTheTaxCharged_AndCancellingOneRestoresIt()
    {
        var invoiceId = await PostSalesInvoiceAsync();

        await IssueCreditNoteAsync(invoiceId, 100m);
        await IssueCreditNoteAsync(invoiceId, 100m);
        var last = await IssueCreditNoteAsync(invoiceId, 245m);

        var summary = await SummaryAsync();
        Assert.Equal(0m, summary.TotalOutputTax);
        Assert.Equal(0m, summary.TotalOutputTaxable);

        var cancelled = await new CancelCustomerCreditNoteCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider())
            .Handle(new CancelCustomerCreditNoteCommand(last, _fiscalPeriodId, Date, null), CancellationToken.None);
        Assert.True(cancelled.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var creditNotes = await _fixture.DbContext.CustomerCreditNotes.AsNoTracking()
            .Where(n => n.Status == CustomerCreditNoteStatus.Posted).ToListAsync();
        var afterCancel = await SummaryAsync();
        Assert.Equal(45m - creditNotes.Sum(n => n.TaxAmount), afterCancel.TotalOutputTax);
    }

    [Fact]
    public async Task DebitNote_ReversesExpenseAndInputTaxInProportion()
    {
        var invoice = PurchaseInvoice.Create(id => $"PI-{id:N}"[..10], _supplierId, _fiscalPeriodId, Date, _payableId, _expenseId, _inputTaxId);
        invoice.SetLines([new InvoiceLineDraft(null, "Gloves", 10m, 20m) { Tax = InvoiceLineTax.ForCode(_vatId, 15m) }]);
        _fixture.DbContext.PurchaseInvoices.Add(invoice);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var posted = await new PostPurchaseInvoiceCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider())
            .Handle(new PostPurchaseInvoiceCommand(invoice.Id), CancellationToken.None);
        Assert.True(posted.IsSuccess, posted.IsFailure ? posted.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await new IssueSupplierDebitNoteCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider())
            .Handle(new IssueSupplierDebitNoteCommand(invoice.Id, 46m, _fiscalPeriodId, Date, "Damaged"), CancellationToken.None);
        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);

        var debitNote = await _fixture.DbContext.SupplierDebitNotes.AsNoTracking().SingleAsync();
        Assert.Equal(6m, debitNote.TaxAmount);

        var entry = await _fixture.DbContext.JournalEntries.AsNoTracking().Include(e => e.Lines).SingleAsync(e => e.Id == debitNote.JournalEntryId);
        Assert.Equal(46m, entry.Lines.Single(l => l.AccountId == _payableId).DebitAmount);
        Assert.Equal(40m, entry.Lines.Single(l => l.AccountId == _expenseId).CreditAmount);
        Assert.Equal(6m, entry.Lines.Single(l => l.AccountId == _inputTaxId).CreditAmount);

        var summary = await SummaryAsync();
        Assert.Equal(24m, summary.TotalInputTax);
    }

    public void Dispose() => _fixture.Dispose();
}
