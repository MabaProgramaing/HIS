using GreenLand.Application.Features.Billing.SupplierPayments.Commands.ApplySupplierCredit;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.SupplierPayments;

public class ApplySupplierCreditCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _supplierId;
    private readonly Guid _invoiceId;
    private readonly Guid _otherSupplierInvoiceId;
    private readonly Guid _payableAccountId;
    private readonly Guid _advanceAccountId;
    private readonly Guid _fiscalPeriodId;
    private readonly Guid _advancePaymentId;

    public ApplySupplierCreditCommandHandlerTests()
    {
        var currency = Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true);
        var supplier = Supplier.Create("SUP1", "Acme Supplies", null, 30);
        var otherSupplier = Supplier.Create("SUP2", "Other Supplies", null, 30);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var fiscalPeriod = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var payable = Account.Create("2100", "Accounts Payable", AccountType.Liability, isPostingAccount: true);
        var expense = Account.Create("5000", "Operating Expense", AccountType.Expense, isPostingAccount: true);
        var cash = Account.Create("1010", "Cash", AccountType.Asset, isPostingAccount: true);
        var advanceAccount = Account.Create("1300", "Supplier Advances", AccountType.Asset, isPostingAccount: true);

        var invoice = PurchaseInvoice.Create(
            id => $"PINV-{id:N}", supplier.Id, fiscalPeriod.Id, new DateOnly(2026, 1, 15), payable.Id, expense.Id, 300m);
        invoice.MarkPosted(Guid.NewGuid());

        var otherSupplierInvoice = PurchaseInvoice.Create(
            id => $"PINV-{id:N}", otherSupplier.Id, fiscalPeriod.Id, new DateOnly(2026, 1, 15), payable.Id, expense.Id, 300m);
        otherSupplierInvoice.MarkPosted(Guid.NewGuid());

        var advanceJournalEntry = JournalEntry.Create(id => $"JE-{id:N}", fiscalPeriod.Id, new DateOnly(2026, 1, 10), "Advance", "SupplierAdvance", null);
        advanceJournalEntry.AddLine(JournalEntryLine.Create(advanceAccount.Id, 200m, 0m, currency.Code, 1m, 200m, 0m));
        advanceJournalEntry.AddLine(JournalEntryLine.Create(cash.Id, 0m, 200m, currency.Code, 1m, 0m, 200m));
        advanceJournalEntry.SubmitForApproval();
        advanceJournalEntry.Approve();
        advanceJournalEntry.Post(DateTimeOffset.UtcNow);

        var advancePayment = SupplierPayment.Create(
            id => $"PMT-{id:N}"[..8], supplier.Id, fiscalPeriod.Id, new DateOnly(2026, 1, 10),
            cash.Id, advanceJournalEntry.Id, "Advance", unappliedAmount: 200m, advanceAccountId: advanceAccount.Id);

        _fixture.DbContext.Currencies.Add(currency);
        _fixture.DbContext.BillingSuppliers.AddRange(supplier, otherSupplier);
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(fiscalPeriod);
        _fixture.DbContext.Accounts.AddRange(payable, expense, cash, advanceAccount);
        _fixture.DbContext.PurchaseInvoices.AddRange(invoice, otherSupplierInvoice);
        _fixture.DbContext.JournalEntries.Add(advanceJournalEntry);
        _fixture.DbContext.SupplierPayments.Add(advancePayment);
        _fixture.DbContext.SaveChanges();

        _supplierId = supplier.Id;
        _invoiceId = invoice.Id;
        _otherSupplierInvoiceId = otherSupplierInvoice.Id;
        _payableAccountId = payable.Id;
        _advanceAccountId = advanceAccount.Id;
        _fiscalPeriodId = fiscalPeriod.Id;
        _advancePaymentId = advancePayment.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private ApplySupplierCreditCommandHandler CreateHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());

    [Fact]
    public async Task Handle_ValidApplication_ReducesInvoiceBalanceAndPostsBalancedJournalEntry()
    {
        var command = new ApplySupplierCreditCommand(_advancePaymentId, _invoiceId, 80m, _fiscalPeriodId, new DateOnly(2026, 1, 25), null);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var invoice = await _fixture.DbContext.PurchaseInvoices.FirstAsync(i => i.Id == _invoiceId);
        Assert.Equal(PurchaseInvoiceStatus.PartiallyPaid, invoice.Status);
        Assert.Equal(80m, invoice.AmountPaid);

        var payment = await _fixture.DbContext.SupplierPayments.Include(p => p.CreditApplications).FirstAsync(p => p.Id == _advancePaymentId);
        Assert.Equal(120m, payment.RemainingCredit);

        var journalEntry = await _fixture.DbContext.JournalEntries.Include(e => e.Lines).FirstAsync(e => e.Id == result.Value);
        Assert.Equal(JournalEntryStatus.Posted, journalEntry.Status);
        Assert.Equal("SupplierCreditApplication", journalEntry.SourceType);

        var payableLine = journalEntry.Lines.Single(l => l.AccountId == _payableAccountId);
        Assert.Equal(80m, payableLine.DebitAmount);
        var advanceLine = journalEntry.Lines.Single(l => l.AccountId == _advanceAccountId);
        Assert.Equal(80m, advanceLine.CreditAmount);
    }

    [Fact]
    public async Task Handle_ExceedingRemainingCredit_Fails()
    {
        var command = new ApplySupplierCreditCommand(_advancePaymentId, _invoiceId, 201m, _fiscalPeriodId, new DateOnly(2026, 1, 25), null);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("SupplierCredit.ExceedsRemainingCredit", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_InvoiceBelongsToDifferentSupplier_Fails()
    {
        var command = new ApplySupplierCreditCommand(_advancePaymentId, _otherSupplierInvoiceId, 50m, _fiscalPeriodId, new DateOnly(2026, 1, 25), null);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("SupplierCredit.InvoiceSupplierMismatch", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_ClosedFiscalPeriod_Fails()
    {
        var fiscalPeriod = await _fixture.DbContext.FiscalPeriods.FirstAsync(p => p.Id == _fiscalPeriodId);
        fiscalPeriod.Close();
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var command = new ApplySupplierCreditCommand(_advancePaymentId, _invoiceId, 50m, _fiscalPeriodId, new DateOnly(2026, 1, 25), null);
        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("SupplierCredit.PeriodClosed", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
