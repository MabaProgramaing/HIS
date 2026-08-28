using GreenLand.Application.Features.Billing.CustomerPayments.Commands.ApplyCustomerCredit;
using GreenLand.Application.Features.Billing.CustomerPayments.Commands.CancelCustomerPayment;
using GreenLand.Application.Features.Billing.CustomerPayments.Commands.RecordCustomerAdvance;
using GreenLand.Application.Features.Billing.CustomerPayments.Commands.RecordCustomerPayment;
using GreenLand.Application.Features.Billing.CustomerPayments.Commands.RefundCustomerCredit;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.CustomerPayments;

public class CancelCustomerPaymentCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _customerId;
    private readonly Guid _invoiceAId;
    private readonly Guid _invoiceBId;
    private readonly Guid _cashAccountId;
    private readonly Guid _receivableAccountId;
    private readonly Guid _advanceAccountId;
    private readonly Guid _fiscalPeriodId;

    public CancelCustomerPaymentCommandHandlerTests()
    {
        var currency = Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true);
        var customer = Customer.Create("CUST1", "Acme Corp", null, 5000m, 30);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var fiscalPeriod = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var receivable = Account.Create("1200", "Accounts Receivable", AccountType.Asset, isPostingAccount: true);
        var revenue = Account.Create("4000", "Sales Revenue", AccountType.Revenue, isPostingAccount: true);
        var cash = Account.Create("1010", "Cash", AccountType.Asset, isPostingAccount: true);
        var advanceAccount = Account.Create("2200", "Customer Advances", AccountType.Liability, isPostingAccount: true);

        var invoiceA = SalesInvoice.Create(
            id => $"INV-{id:N}", customer.Id, fiscalPeriod.Id, new DateOnly(2026, 1, 15), receivable.Id, revenue.Id, 500m);
        invoiceA.MarkPosted(Guid.NewGuid());

        var invoiceB = SalesInvoice.Create(
            id => $"INV-{id:N}", customer.Id, fiscalPeriod.Id, new DateOnly(2026, 1, 16), receivable.Id, revenue.Id, 300m);
        invoiceB.MarkPosted(Guid.NewGuid());

        _fixture.DbContext.Currencies.Add(currency);
        _fixture.DbContext.Customers.Add(customer);
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(fiscalPeriod);
        _fixture.DbContext.Accounts.AddRange(receivable, revenue, cash, advanceAccount);
        _fixture.DbContext.SalesInvoices.AddRange(invoiceA, invoiceB);
        _fixture.DbContext.SaveChanges();

        _customerId = customer.Id;
        _invoiceAId = invoiceA.Id;
        _invoiceBId = invoiceB.Id;
        _cashAccountId = cash.Id;
        _receivableAccountId = receivable.Id;
        _advanceAccountId = advanceAccount.Id;
        _fiscalPeriodId = fiscalPeriod.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private RecordCustomerPaymentCommandHandler CreateRecordHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());

    private CancelCustomerPaymentCommandHandler CreateCancelHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());

    private async Task<Guid> RecordPaymentAsync(params CustomerPaymentAllocationInput[] allocations)
    {
        var result = await CreateRecordHandler().Handle(
            new RecordCustomerPaymentCommand(_customerId, _fiscalPeriodId, new DateOnly(2026, 1, 20), _cashAccountId, "Settlement", allocations),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        return result.Value;
    }

    [Fact]
    public async Task Handle_SingleAllocationPayment_ReversesJournalEntryAndRollsBackInvoiceToPosted()
    {
        var paymentId = await RecordPaymentAsync(new CustomerPaymentAllocationInput(_invoiceAId, 500m));

        var result = await CreateCancelHandler().Handle(
            new CancelCustomerPaymentCommand(paymentId, _fiscalPeriodId, new DateOnly(2026, 1, 25), null), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var payment = await _fixture.DbContext.CustomerPayments.FirstAsync(p => p.Id == paymentId);
        Assert.Equal(CustomerPaymentStatus.Cancelled, payment.Status);

        var invoice = await _fixture.DbContext.SalesInvoices.FirstAsync(i => i.Id == _invoiceAId);
        Assert.Equal(SalesInvoiceStatus.Posted, invoice.Status);
        Assert.Equal(0m, invoice.AmountPaid);

        var originalEntry = await _fixture.DbContext.JournalEntries.FirstAsync(e => e.Id == payment.JournalEntryId);
        Assert.Equal(JournalEntryStatus.Reversed, originalEntry.Status);
        Assert.Equal(result.Value, originalEntry.ReversedByJournalEntryId);

        var reversal = await _fixture.DbContext.JournalEntries.Include(e => e.Lines).FirstAsync(e => e.Id == result.Value);
        Assert.Equal(JournalEntryStatus.Posted, reversal.Status);
        Assert.Equal(originalEntry.Id, reversal.ReversalOfJournalEntryId);

        var cashLine = reversal.Lines.Single(l => l.AccountId == _cashAccountId);
        Assert.Equal(500m, cashLine.CreditAmount);
        var receivableLine = reversal.Lines.Single(l => l.AccountId == _receivableAccountId);
        Assert.Equal(500m, receivableLine.DebitAmount);
    }

    [Fact]
    public async Task Handle_MultiAllocationPayment_RollsBackBothInvoicesToPartiallyPaidOrPosted()
    {
        var paymentId = await RecordPaymentAsync(
            new CustomerPaymentAllocationInput(_invoiceAId, 500m), new CustomerPaymentAllocationInput(_invoiceBId, 300m));

        var result = await CreateCancelHandler().Handle(
            new CancelCustomerPaymentCommand(paymentId, _fiscalPeriodId, new DateOnly(2026, 1, 25), null), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var invoiceA = await _fixture.DbContext.SalesInvoices.FirstAsync(i => i.Id == _invoiceAId);
        var invoiceB = await _fixture.DbContext.SalesInvoices.FirstAsync(i => i.Id == _invoiceBId);
        Assert.Equal(SalesInvoiceStatus.Posted, invoiceA.Status);
        Assert.Equal(SalesInvoiceStatus.Posted, invoiceB.Status);
        Assert.Equal(0m, invoiceA.AmountPaid);
        Assert.Equal(0m, invoiceB.AmountPaid);

        var reversal = await _fixture.DbContext.JournalEntries.Include(e => e.Lines).FirstAsync(e => e.Id == result.Value);
        Assert.Equal(3, reversal.Lines.Count);
        Assert.Equal(800m, reversal.Lines.Sum(l => l.CreditAmount));
        Assert.Equal(800m, reversal.Lines.Sum(l => l.DebitAmount));
    }

    [Fact]
    public async Task Handle_AlreadyCancelledPayment_Fails()
    {
        var paymentId = await RecordPaymentAsync(new CustomerPaymentAllocationInput(_invoiceAId, 500m));
        await CreateCancelHandler().Handle(new CancelCustomerPaymentCommand(paymentId, _fiscalPeriodId, new DateOnly(2026, 1, 25), null), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateCancelHandler().Handle(
            new CancelCustomerPaymentCommand(paymentId, _fiscalPeriodId, new DateOnly(2026, 1, 26), null), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("CustomerPayment.AlreadyCancelled", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_NonExistentPayment_Fails()
    {
        var result = await CreateCancelHandler().Handle(
            new CancelCustomerPaymentCommand(Guid.NewGuid(), _fiscalPeriodId, new DateOnly(2026, 1, 25), null), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("CustomerPayment.NotFound", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_ClosedFiscalPeriod_Fails()
    {
        var paymentId = await RecordPaymentAsync(new CustomerPaymentAllocationInput(_invoiceAId, 500m));

        var fiscalPeriod = await _fixture.DbContext.FiscalPeriods.FirstAsync(p => p.Id == _fiscalPeriodId);
        fiscalPeriod.Close();
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateCancelHandler().Handle(
            new CancelCustomerPaymentCommand(paymentId, _fiscalPeriodId, new DateOnly(2026, 1, 25), null), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("CustomerPayment.PeriodClosed", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_AdvanceWithCreditAlreadyApplied_Fails()
    {
        var recordResult = await new RecordCustomerAdvanceCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider())
            .Handle(new RecordCustomerAdvanceCommand(_customerId, _fiscalPeriodId, new DateOnly(2026, 1, 10), _cashAccountId, _advanceAccountId, 300m, "Deposit"), CancellationToken.None);
        Assert.True(recordResult.IsSuccess);
        var advancePaymentId = recordResult.Value;
        _fixture.DbContext.ChangeTracker.Clear();

        var applyResult = await new ApplyCustomerCreditCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider())
            .Handle(new ApplyCustomerCreditCommand(advancePaymentId, _invoiceAId, 100m, _fiscalPeriodId, new DateOnly(2026, 1, 20), null), CancellationToken.None);
        Assert.True(applyResult.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateCancelHandler().Handle(
            new CancelCustomerPaymentCommand(advancePaymentId, _fiscalPeriodId, new DateOnly(2026, 1, 25), null), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("CustomerPayment.HasCreditApplications", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_AdvanceWithRefundAlreadyIssued_Fails()
    {
        var recordResult = await new RecordCustomerAdvanceCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider())
            .Handle(new RecordCustomerAdvanceCommand(_customerId, _fiscalPeriodId, new DateOnly(2026, 1, 10), _cashAccountId, _advanceAccountId, 300m, "Deposit"), CancellationToken.None);
        Assert.True(recordResult.IsSuccess);
        var advancePaymentId = recordResult.Value;
        _fixture.DbContext.ChangeTracker.Clear();

        var refundResult = await new RefundCustomerCreditCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider())
            .Handle(new RefundCustomerCreditCommand(advancePaymentId, 100m, _cashAccountId, _fiscalPeriodId, new DateOnly(2026, 1, 20), null), CancellationToken.None);
        Assert.True(refundResult.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateCancelHandler().Handle(
            new CancelCustomerPaymentCommand(advancePaymentId, _fiscalPeriodId, new DateOnly(2026, 1, 25), null), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("CustomerPayment.HasRefunds", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
