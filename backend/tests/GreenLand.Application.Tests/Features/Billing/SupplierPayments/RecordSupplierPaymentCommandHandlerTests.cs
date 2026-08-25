using GreenLand.Application.Features.Billing.SupplierPayments.Commands.RecordSupplierPayment;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.SupplierPayments;

public class RecordSupplierPaymentCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _postedInvoiceId;
    private readonly Guid _cashAccountId;
    private readonly Guid _payableAccountId;
    private readonly Guid _fiscalPeriodId;

    public RecordSupplierPaymentCommandHandlerTests()
    {
        var currency = Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true);
        var supplier = Supplier.Create("SUP1", "Acme Supplies", null, 30);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var fiscalPeriod = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var payable = Account.Create("2100", "Accounts Payable", AccountType.Liability, isPostingAccount: true);
        var expense = Account.Create("5000", "Operating Expense", AccountType.Expense, isPostingAccount: true);
        var cash = Account.Create("1010", "Cash", AccountType.Asset, isPostingAccount: true);

        var invoice = PurchaseInvoice.Create(
            id => $"PINV-{id:N}"[..8], supplier.Id, fiscalPeriod.Id, new DateOnly(2026, 1, 15), payable.Id, expense.Id, 300m);
        invoice.MarkPosted(Guid.NewGuid());

        _fixture.DbContext.Currencies.Add(currency);
        _fixture.DbContext.BillingSuppliers.Add(supplier);
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(fiscalPeriod);
        _fixture.DbContext.Accounts.AddRange(payable, expense, cash);
        _fixture.DbContext.PurchaseInvoices.Add(invoice);
        _fixture.DbContext.SaveChanges();

        _postedInvoiceId = invoice.Id;
        _cashAccountId = cash.Id;
        _payableAccountId = payable.Id;
        _fiscalPeriodId = fiscalPeriod.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private RecordSupplierPaymentCommandHandler CreateHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());

    [Fact]
    public async Task Handle_FullAmount_RecordsPaymentAndMarksInvoicePaid()
    {
        var command = new RecordSupplierPaymentCommand(_postedInvoiceId, 300m, new DateOnly(2026, 1, 20), _cashAccountId, "Full settlement");

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var invoice = await _fixture.DbContext.PurchaseInvoices.FirstAsync(i => i.Id == _postedInvoiceId);
        Assert.Equal(PurchaseInvoiceStatus.Paid, invoice.Status);
        Assert.Equal(300m, invoice.AmountPaid);
        Assert.Equal(0m, invoice.Balance);

        var payment = await _fixture.DbContext.SupplierPayments.FirstAsync(p => p.Id == result.Value);
        Assert.Equal(300m, payment.Amount);

        var journalEntry = await _fixture.DbContext.JournalEntries
            .Include(e => e.Lines)
            .FirstAsync(e => e.Id == payment.JournalEntryId);

        Assert.Equal(JournalEntryStatus.Posted, journalEntry.Status);
        Assert.Equal("SupplierPayment", journalEntry.SourceType);
        Assert.Equal(_postedInvoiceId, journalEntry.SourceId);

        var payableLine = journalEntry.Lines.Single(l => l.AccountId == _payableAccountId);
        var cashLine = journalEntry.Lines.Single(l => l.AccountId == _cashAccountId);
        Assert.Equal(300m, payableLine.DebitAmount);
        Assert.Equal(300m, cashLine.CreditAmount);
    }

    [Fact]
    public async Task Handle_PartialAmount_MarksInvoicePartiallyPaidAndAllowsAnotherPayment()
    {
        var first = await CreateHandler().Handle(new RecordSupplierPaymentCommand(_postedInvoiceId, 100m, new DateOnly(2026, 1, 20), _cashAccountId, null), CancellationToken.None);
        Assert.True(first.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var afterFirst = await _fixture.DbContext.PurchaseInvoices.FirstAsync(i => i.Id == _postedInvoiceId);
        Assert.Equal(PurchaseInvoiceStatus.PartiallyPaid, afterFirst.Status);
        Assert.Equal(200m, afterFirst.Balance);

        var second = await CreateHandler().Handle(new RecordSupplierPaymentCommand(_postedInvoiceId, 200m, new DateOnly(2026, 1, 25), _cashAccountId, null), CancellationToken.None);
        Assert.True(second.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var afterSecond = await _fixture.DbContext.PurchaseInvoices.FirstAsync(i => i.Id == _postedInvoiceId);
        Assert.Equal(PurchaseInvoiceStatus.Paid, afterSecond.Status);
        Assert.Equal(0m, afterSecond.Balance);

        Assert.Equal(2, await _fixture.DbContext.SupplierPayments.CountAsync(p => p.PurchaseInvoiceId == _postedInvoiceId));
    }

    [Fact]
    public async Task Handle_AmountExceedingBalance_Fails()
    {
        var result = await CreateHandler().Handle(new RecordSupplierPaymentCommand(_postedInvoiceId, 400m, new DateOnly(2026, 1, 20), _cashAccountId, null), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("SupplierPayment.ExceedsBalance", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_AlreadyPaidInvoice_Fails()
    {
        await CreateHandler().Handle(new RecordSupplierPaymentCommand(_postedInvoiceId, 300m, new DateOnly(2026, 1, 20), _cashAccountId, null), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new RecordSupplierPaymentCommand(_postedInvoiceId, 1m, new DateOnly(2026, 1, 21), _cashAccountId, null), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("SupplierPayment.InvoiceNotPosted", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_ClosedFiscalPeriod_Fails()
    {
        var fiscalPeriod = await _fixture.DbContext.FiscalPeriods.FirstAsync(p => p.Id == _fiscalPeriodId);
        fiscalPeriod.Close();
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new RecordSupplierPaymentCommand(_postedInvoiceId, 300m, new DateOnly(2026, 1, 20), _cashAccountId, null), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("SupplierPayment.PeriodClosed", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
