using GreenLand.Application.Features.Billing.PurchaseInvoices.Commands.PostPurchaseInvoice;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.PurchaseInvoices;

public class PostPurchaseInvoiceCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _invoiceId;
    private readonly Guid _payableAccountId;
    private readonly Guid _expenseAccountId;
    private readonly Guid _fiscalPeriodId;

    public PostPurchaseInvoiceCommandHandlerTests()
    {
        var currency = Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true);
        var supplier = Supplier.Create("SUP1", "Acme Supplies", null, 30);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var fiscalPeriod = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var payable = Account.Create("2100", "Accounts Payable", AccountType.Liability, isPostingAccount: true);
        var expense = Account.Create("5000", "Operating Expense", AccountType.Expense, isPostingAccount: true);

        var invoice = TestInvoices.Purchase(
            id => $"PINV-{id:N}"[..8], supplier.Id, fiscalPeriod.Id, new DateOnly(2026, 1, 15), payable.Id, expense.Id, 300m, "Office supplies");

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

    private PostPurchaseInvoiceCommandHandler CreateHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());

    [Fact]
    public async Task Handle_DraftInvoice_PostsAndCreatesBalancedJournalEntry()
    {
        var result = await CreateHandler().Handle(new PostPurchaseInvoiceCommand(_invoiceId), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var invoice = await _fixture.DbContext.PurchaseInvoices.FirstAsync(i => i.Id == _invoiceId);
        Assert.Equal(PurchaseInvoiceStatus.Posted, invoice.Status);
        Assert.NotNull(invoice.JournalEntryId);

        var journalEntry = await _fixture.DbContext.JournalEntries
            .Include(e => e.Lines)
            .FirstAsync(e => e.Id == invoice.JournalEntryId);

        Assert.Equal(JournalEntryStatus.Posted, journalEntry.Status);
        Assert.Equal("PurchaseInvoice", journalEntry.SourceType);
        Assert.Equal(_invoiceId, journalEntry.SourceId);
        Assert.Equal(2, journalEntry.Lines.Count);

        var expenseLine = journalEntry.Lines.Single(l => l.AccountId == _expenseAccountId);
        var payableLine = journalEntry.Lines.Single(l => l.AccountId == _payableAccountId);

        Assert.Equal(300m, expenseLine.DebitAmount);
        Assert.Equal(0m, expenseLine.CreditAmount);
        Assert.Equal(0m, payableLine.DebitAmount);
        Assert.Equal(300m, payableLine.CreditAmount);
    }

    [Fact]
    public async Task Handle_AlreadyPostedInvoice_Fails()
    {
        await CreateHandler().Handle(new PostPurchaseInvoiceCommand(_invoiceId), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new PostPurchaseInvoiceCommand(_invoiceId), CancellationToken.None);

        Assert.True(result.IsFailure);
    }

    [Fact]
    public async Task Handle_ClosedFiscalPeriod_Fails()
    {
        var fiscalPeriod = await _fixture.DbContext.FiscalPeriods.FirstAsync(p => p.Id == _fiscalPeriodId);
        fiscalPeriod.Close();
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new PostPurchaseInvoiceCommand(_invoiceId), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PurchaseInvoice.PeriodClosed", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_MultiLineTaxedInvoice_DebitsExpensesAndInputTaxAndRecordsTaxTransactions()
    {
        var freight = Account.Create("5100", "Freight", AccountType.Expense, isPostingAccount: true);
        var taxReceivable = Account.Create("1400", "VAT Receivable", AccountType.Asset, isPostingAccount: true);
        var vat = TaxCode.Create("VAT15", "Standard VAT", 15m, new DateOnly(2026, 1, 1), null);
        var supplierId = (await _fixture.DbContext.BillingSuppliers.FirstAsync()).Id;

        var invoice = PurchaseInvoice.Create(
            id => $"PINV-{id:N}", supplierId, _fiscalPeriodId, new DateOnly(2026, 1, 20), _payableAccountId, _expenseAccountId, taxReceivable.Id);
        invoice.SetLines(
        [
            new InvoiceLineDraft(null, "Gauze", 10m, 12m)
            {
                DiscountType = InvoiceDiscountType.FixedAmount, DiscountValue = 20m, Tax = InvoiceLineTax.ForCode(vat.Id, 15m),
            },
            new InvoiceLineDraft(null, "Courier", 1m, 40m) { AccountId = freight.Id, Tax = InvoiceLineTax.ForCode(vat.Id, 15m) },
        ]);

        _fixture.DbContext.Accounts.AddRange(freight, taxReceivable);
        _fixture.DbContext.TaxCodes.Add(vat);
        _fixture.DbContext.PurchaseInvoices.Add(invoice);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new PostPurchaseInvoiceCommand(invoice.Id), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);

        var posted = await _fixture.DbContext.PurchaseInvoices.FirstAsync(i => i.Id == invoice.Id);
        var journalEntry = await _fixture.DbContext.JournalEntries.Include(e => e.Lines).FirstAsync(e => e.Id == posted.JournalEntryId);

        // Net 100 + 40 = 140, tax 15 + 6 = 21, total 161.
        Assert.Equal(4, journalEntry.Lines.Count);
        Assert.Equal(journalEntry.Lines.Sum(l => l.DebitAmount), journalEntry.Lines.Sum(l => l.CreditAmount));
        Assert.Equal(100m, journalEntry.Lines.Single(l => l.AccountId == _expenseAccountId).DebitAmount);
        Assert.Equal(40m, journalEntry.Lines.Single(l => l.AccountId == freight.Id).DebitAmount);
        Assert.Equal(21m, journalEntry.Lines.Single(l => l.AccountId == taxReceivable.Id).DebitAmount);
        Assert.Equal(161m, journalEntry.Lines.Single(l => l.AccountId == _payableAccountId).CreditAmount);

        var transactions = await _fixture.DbContext.TaxTransactions.ToListAsync();
        Assert.Equal(2, transactions.Count);
        Assert.All(transactions, t =>
        {
            Assert.Equal(TaxDirection.Input, t.Direction);
            Assert.Equal(taxReceivable.Id, t.TaxAccountId);
            Assert.Equal(posted.JournalEntryId, t.JournalEntryId);
        });
        Assert.Equal(21m, transactions.Sum(t => t.TaxAmount));
    }

    public void Dispose() => _fixture.Dispose();
}
