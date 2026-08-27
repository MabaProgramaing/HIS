using GreenLand.Application.Features.Billing.SupplierPayments.Commands.ApplySupplierCredit;
using GreenLand.Application.Features.Billing.SupplierPayments.Commands.CancelSupplierPayment;
using GreenLand.Application.Features.Billing.SupplierPayments.Commands.RecordSupplierAdvance;
using GreenLand.Application.Features.Billing.SupplierPayments.Commands.RecordSupplierPayment;
using GreenLand.Application.Features.Billing.SupplierPayments.Commands.RefundSupplierCredit;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.SupplierPayments;

public class CancelSupplierPaymentCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _supplierId;
    private readonly Guid _invoiceAId;
    private readonly Guid _invoiceBId;
    private readonly Guid _cashAccountId;
    private readonly Guid _payableAccountId;
    private readonly Guid _advanceAccountId;
    private readonly Guid _fiscalPeriodId;

    public CancelSupplierPaymentCommandHandlerTests()
    {
        var currency = Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true);
        var supplier = Supplier.Create("SUP1", "Acme Supplies", null, 30);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var fiscalPeriod = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var payable = Account.Create("2100", "Accounts Payable", AccountType.Liability, isPostingAccount: true);
        var expense = Account.Create("5000", "Operating Expense", AccountType.Expense, isPostingAccount: true);
        var cash = Account.Create("1010", "Cash", AccountType.Asset, isPostingAccount: true);
        var advanceAccount = Account.Create("1300", "Supplier Advances", AccountType.Asset, isPostingAccount: true);

        var invoiceA = PurchaseInvoice.Create(
            id => $"PINV-{id:N}", supplier.Id, fiscalPeriod.Id, new DateOnly(2026, 1, 15), payable.Id, expense.Id, 300m);
        invoiceA.MarkPosted(Guid.NewGuid());

        var invoiceB = PurchaseInvoice.Create(
            id => $"PINV-{id:N}", supplier.Id, fiscalPeriod.Id, new DateOnly(2026, 1, 16), payable.Id, expense.Id, 200m);
        invoiceB.MarkPosted(Guid.NewGuid());

        _fixture.DbContext.Currencies.Add(currency);
        _fixture.DbContext.BillingSuppliers.Add(supplier);
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(fiscalPeriod);
        _fixture.DbContext.Accounts.AddRange(payable, expense, cash, advanceAccount);
        _fixture.DbContext.PurchaseInvoices.AddRange(invoiceA, invoiceB);
        _fixture.DbContext.SaveChanges();

        _supplierId = supplier.Id;
        _invoiceAId = invoiceA.Id;
        _invoiceBId = invoiceB.Id;
        _cashAccountId = cash.Id;
        _payableAccountId = payable.Id;
        _advanceAccountId = advanceAccount.Id;
        _fiscalPeriodId = fiscalPeriod.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private RecordSupplierPaymentCommandHandler CreateRecordHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());

    private CancelSupplierPaymentCommandHandler CreateCancelHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());

    private async Task<Guid> RecordPaymentAsync(params SupplierPaymentAllocationInput[] allocations)
    {
        var result = await CreateRecordHandler().Handle(
            new RecordSupplierPaymentCommand(_supplierId, _fiscalPeriodId, new DateOnly(2026, 1, 20), _cashAccountId, "Settlement", allocations),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        return result.Value;
    }

    [Fact]
    public async Task Handle_SingleAllocationPayment_ReversesJournalEntryAndRollsBackInvoiceToPosted()
    {
        var paymentId = await RecordPaymentAsync(new SupplierPaymentAllocationInput(_invoiceAId, 300m));

        var result = await CreateCancelHandler().Handle(
            new CancelSupplierPaymentCommand(paymentId, _fiscalPeriodId, new DateOnly(2026, 1, 25), null), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var payment = await _fixture.DbContext.SupplierPayments.FirstAsync(p => p.Id == paymentId);
        Assert.Equal(SupplierPaymentStatus.Cancelled, payment.Status);

        var invoice = await _fixture.DbContext.PurchaseInvoices.FirstAsync(i => i.Id == _invoiceAId);
        Assert.Equal(PurchaseInvoiceStatus.Posted, invoice.Status);
        Assert.Equal(0m, invoice.AmountPaid);

        var originalEntry = await _fixture.DbContext.JournalEntries.FirstAsync(e => e.Id == payment.JournalEntryId);
        Assert.Equal(JournalEntryStatus.Reversed, originalEntry.Status);

        var reversal = await _fixture.DbContext.JournalEntries.Include(e => e.Lines).FirstAsync(e => e.Id == result.Value);
        Assert.Equal(JournalEntryStatus.Posted, reversal.Status);

        var cashLine = reversal.Lines.Single(l => l.AccountId == _cashAccountId);
        Assert.Equal(300m, cashLine.DebitAmount);
        var payableLine = reversal.Lines.Single(l => l.AccountId == _payableAccountId);
        Assert.Equal(300m, payableLine.CreditAmount);
    }

    [Fact]
    public async Task Handle_MultiAllocationPayment_RollsBackBothInvoices()
    {
        var paymentId = await RecordPaymentAsync(
            new SupplierPaymentAllocationInput(_invoiceAId, 300m), new SupplierPaymentAllocationInput(_invoiceBId, 200m));

        var result = await CreateCancelHandler().Handle(
            new CancelSupplierPaymentCommand(paymentId, _fiscalPeriodId, new DateOnly(2026, 1, 25), null), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var invoiceA = await _fixture.DbContext.PurchaseInvoices.FirstAsync(i => i.Id == _invoiceAId);
        var invoiceB = await _fixture.DbContext.PurchaseInvoices.FirstAsync(i => i.Id == _invoiceBId);
        Assert.Equal(PurchaseInvoiceStatus.Posted, invoiceA.Status);
        Assert.Equal(PurchaseInvoiceStatus.Posted, invoiceB.Status);
        Assert.Equal(0m, invoiceA.AmountPaid);
        Assert.Equal(0m, invoiceB.AmountPaid);
    }

    [Fact]
    public async Task Handle_AlreadyCancelledPayment_Fails()
    {
        var paymentId = await RecordPaymentAsync(new SupplierPaymentAllocationInput(_invoiceAId, 300m));
        await CreateCancelHandler().Handle(new CancelSupplierPaymentCommand(paymentId, _fiscalPeriodId, new DateOnly(2026, 1, 25), null), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateCancelHandler().Handle(
            new CancelSupplierPaymentCommand(paymentId, _fiscalPeriodId, new DateOnly(2026, 1, 26), null), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("SupplierPayment.AlreadyCancelled", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_ClosedFiscalPeriod_Fails()
    {
        var paymentId = await RecordPaymentAsync(new SupplierPaymentAllocationInput(_invoiceAId, 300m));

        var fiscalPeriod = await _fixture.DbContext.FiscalPeriods.FirstAsync(p => p.Id == _fiscalPeriodId);
        fiscalPeriod.Close();
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateCancelHandler().Handle(
            new CancelSupplierPaymentCommand(paymentId, _fiscalPeriodId, new DateOnly(2026, 1, 25), null), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("SupplierPayment.PeriodClosed", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_AdvanceWithCreditAlreadyApplied_Fails()
    {
        var recordResult = await new RecordSupplierAdvanceCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider())
            .Handle(new RecordSupplierAdvanceCommand(_supplierId, _fiscalPeriodId, new DateOnly(2026, 1, 10), _cashAccountId, _advanceAccountId, 200m, "Advance"), CancellationToken.None);
        Assert.True(recordResult.IsSuccess);
        var advancePaymentId = recordResult.Value;
        _fixture.DbContext.ChangeTracker.Clear();

        var applyResult = await new ApplySupplierCreditCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider())
            .Handle(new ApplySupplierCreditCommand(advancePaymentId, _invoiceAId, 100m, _fiscalPeriodId, new DateOnly(2026, 1, 20), null), CancellationToken.None);
        Assert.True(applyResult.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateCancelHandler().Handle(
            new CancelSupplierPaymentCommand(advancePaymentId, _fiscalPeriodId, new DateOnly(2026, 1, 25), null), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("SupplierPayment.HasCreditApplications", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_AdvanceWithRefundAlreadyIssued_Fails()
    {
        var recordResult = await new RecordSupplierAdvanceCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider())
            .Handle(new RecordSupplierAdvanceCommand(_supplierId, _fiscalPeriodId, new DateOnly(2026, 1, 10), _cashAccountId, _advanceAccountId, 200m, "Advance"), CancellationToken.None);
        Assert.True(recordResult.IsSuccess);
        var advancePaymentId = recordResult.Value;
        _fixture.DbContext.ChangeTracker.Clear();

        var refundResult = await new RefundSupplierCreditCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider())
            .Handle(new RefundSupplierCreditCommand(advancePaymentId, 100m, _cashAccountId, _fiscalPeriodId, new DateOnly(2026, 1, 20), null), CancellationToken.None);
        Assert.True(refundResult.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateCancelHandler().Handle(
            new CancelSupplierPaymentCommand(advancePaymentId, _fiscalPeriodId, new DateOnly(2026, 1, 25), null), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("SupplierPayment.HasRefunds", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
