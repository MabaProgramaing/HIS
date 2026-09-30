using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.CustomerPayments.Commands.CancelCustomerPayment;
using GreenLand.Application.Features.Billing.CustomerPayments.Commands.RecordCustomerAdvance;
using GreenLand.Application.Features.Billing.CustomerPayments.Commands.RecordCustomerPayment;
using GreenLand.Application.Features.Billing.SupplierPayments.Commands.CancelSupplierPayment;
using GreenLand.Application.Features.Billing.SupplierPayments.Commands.RecordSupplierAdvance;
using GreenLand.Application.Features.Billing.SupplierPayments.Commands.RecordSupplierPayment;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Common;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.Payments;

/// <summary>
/// Spec §102 duplicate payment: the same external reference (a bank/wire reference, a cheque number) recorded twice for
/// the same customer or supplier is refused, however it is punctuated, mirroring the duplicate-supplier-invoice rule.
/// A cancelled payment has been undone, so its reference is free to reuse. Both the "normal" recording commands and the
/// advance-recording commands write the same table, so both are covered.
/// </summary>
public class DuplicatePaymentReferenceTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _periodId;
    private readonly Guid _customerId;
    private readonly Guid _otherCustomerId;
    private readonly Guid _supplierId;
    private readonly Guid _cashId;
    private readonly Guid _receivableId;
    private readonly Guid _payableId;
    private readonly Guid _advanceId;
    private readonly Guid _invoiceId;
    private readonly Guid _purchaseInvoiceId;

    public DuplicatePaymentReferenceTests()
    {
        var year = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var period = FiscalPeriod.Create(year.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var customer = Customer.Create("CUST-1", "Acme Corp", null, 0m, 30);
        var otherCustomer = Customer.Create("CUST-2", "Globex", null, 0m, 30);
        var supplier = Supplier.Create("SUP-1", "Acme Supplies", null, 30);
        var cash = Account.Create("1010", "Cash", AccountType.Asset, isPostingAccount: true);
        var receivable = Account.Create("1200", "Accounts Receivable", AccountType.Asset, isPostingAccount: true);
        var revenue = Account.Create("4000", "Sales Revenue", AccountType.Revenue, isPostingAccount: true);
        var payable = Account.Create("2100", "Accounts Payable", AccountType.Liability, isPostingAccount: true);
        var expense = Account.Create("5000", "Office Supplies Expense", AccountType.Expense, isPostingAccount: true);
        var advance = Account.Create("2200", "Customer Advances", AccountType.Liability, isPostingAccount: true);

        var invoice = TestInvoices.Sales(_ => "INV-1", customer.Id, period.Id, new DateOnly(2026, 1, 15), receivable.Id, revenue.Id, 500m);
        invoice.MarkPosted(Guid.NewGuid());
        var purchaseInvoice = TestInvoices.Purchase(_ => "PINV-1", supplier.Id, period.Id, new DateOnly(2026, 1, 15), payable.Id, expense.Id, 500m);
        purchaseInvoice.MarkPosted(Guid.NewGuid());

        _fixture.DbContext.Currencies.Add(Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true));
        _fixture.DbContext.FiscalYears.Add(year);
        _fixture.DbContext.FiscalPeriods.Add(period);
        _fixture.DbContext.Customers.AddRange(customer, otherCustomer);
        _fixture.DbContext.BillingSuppliers.Add(supplier);
        _fixture.DbContext.Accounts.AddRange(cash, receivable, revenue, payable, expense, advance);
        _fixture.DbContext.SalesInvoices.Add(invoice);
        _fixture.DbContext.PurchaseInvoices.Add(purchaseInvoice);
        _fixture.DbContext.SaveChanges();

        _periodId = period.Id;
        _customerId = customer.Id;
        _otherCustomerId = otherCustomer.Id;
        _supplierId = supplier.Id;
        _cashId = cash.Id;
        _receivableId = receivable.Id;
        _payableId = payable.Id;
        _advanceId = advance.Id;
        _invoiceId = invoice.Id;
        _purchaseInvoiceId = purchaseInvoice.Id;
        _fixture.DbContext.ChangeTracker.Clear();
    }

    public void Dispose() => _fixture.Dispose();

    private RecordCustomerPaymentCommandHandler CustomerPaymentHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());
    private RecordCustomerAdvanceCommandHandler CustomerAdvanceHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());
    private RecordSupplierPaymentCommandHandler SupplierPaymentHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());
    private RecordSupplierAdvanceCommandHandler SupplierAdvanceHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());

    private Task<GreenLand.Application.Common.Models.Result<Guid>> RecordCustomerPaymentAsync(string? reference, Guid? customerId = null) =>
        CustomerPaymentHandler().Handle(
            new RecordCustomerPaymentCommand(customerId ?? _customerId, _periodId, new DateOnly(2026, 1, 20), _cashId, null,
                [new CustomerPaymentAllocationInput(_invoiceId, 1m)], reference),
            CancellationToken.None);

    private Task<GreenLand.Application.Common.Models.Result<Guid>> RecordCustomerAdvanceAsync(string? reference) =>
        CustomerAdvanceHandler().Handle(
            new RecordCustomerAdvanceCommand(_customerId, _periodId, new DateOnly(2026, 1, 20), _cashId, _advanceId, 10m, null, reference),
            CancellationToken.None);

    private Task<GreenLand.Application.Common.Models.Result<Guid>> RecordSupplierPaymentAsync(string? reference) =>
        SupplierPaymentHandler().Handle(
            new RecordSupplierPaymentCommand(_supplierId, _periodId, new DateOnly(2026, 1, 20), _cashId, null,
                [new SupplierPaymentAllocationInput(_purchaseInvoiceId, 1m)], reference),
            CancellationToken.None);

    // ------------------------------------------------------------------ the normalizer

    [Theory]
    [InlineData("WIRE-0042", "WIRE0042")]
    [InlineData("wire 0042", "WIRE0042")]
    [InlineData("  Wire/0042 ", "WIRE0042")]
    public void TheKey_KeepsOnlyLettersAndDigits_UpperCased(string typed, string expected)
    {
        Assert.Equal(expected, ExternalReferenceKey.Normalize(typed));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("---")]
    public void NothingToCompare_IsNoKey(string? typed)
    {
        Assert.Null(ExternalReferenceKey.Normalize(typed));
    }

    [Fact]
    public void APaymentWithAReferenceThatHasNothingToCompare_IsRefused_ButNoReferenceAtAllIsFine()
    {
        Assert.Throws<ArgumentException>(() => CustomerPayment.Create(
            _ => "RCPT-1", Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2026, 1, 1), Guid.NewGuid(), Guid.NewGuid(), paymentReference: "---"));

        var plain = CustomerPayment.Create(_ => "RCPT-1", Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2026, 1, 1), Guid.NewGuid(), Guid.NewGuid());
        Assert.Null(plain.PaymentReference);
        Assert.Null(plain.PaymentReferenceKey);
    }

    // ------------------------------------------------------------------ customer payments

    [Fact]
    public async Task TheSameReference_CannotBeRecordedTwiceForACustomer_HoweverItIsPunctuated()
    {
        Assert.True((await RecordCustomerPaymentAsync("WIRE-0042")).IsSuccess);

        foreach (var again in new[] { "WIRE-0042", "wire 0042", "WIRE0042" })
        {
            var result = await RecordCustomerPaymentAsync(again);

            Assert.True(result.IsFailure, again);
            Assert.Equal("CustomerPayment.DuplicatePaymentReference", result.FirstError.Code);
        }

        Assert.Equal(1, await _fixture.DbContext.CustomerPayments.CountAsync());
    }

    [Fact]
    public async Task TheAnswerNamesThePaymentAlreadyRecorded()
    {
        var first = await RecordCustomerPaymentAsync("WIRE-0042");
        var existing = await _fixture.DbContext.CustomerPayments.AsNoTracking().SingleAsync(p => p.Id == first.Value);

        var result = await RecordCustomerPaymentAsync("WIRE-0042");

        Assert.Contains(existing.Number, result.FirstError.Message);
    }

    [Fact]
    public async Task ADifferentCustomer_MayUseTheSameReference_AndNoReferenceIsNeverADuplicate()
    {
        Assert.True((await RecordCustomerPaymentAsync("WIRE-0042")).IsSuccess);

        // A different customer's own advance, not an allocation against the first customer's invoice.
        var otherAdvance = await CustomerAdvanceHandler().Handle(
            new RecordCustomerAdvanceCommand(_otherCustomerId, _periodId, new DateOnly(2026, 1, 20), _cashId, _advanceId, 10m, null, "WIRE-0042"),
            CancellationToken.None);
        Assert.True(otherAdvance.IsSuccess, otherAdvance.IsFailure ? otherAdvance.FirstError.Message : null);

        Assert.True((await RecordCustomerPaymentAsync(null)).IsSuccess);
        Assert.True((await RecordCustomerPaymentAsync(null)).IsSuccess);
    }

    [Fact]
    public async Task ACancelledPayment_DoesNotBlockReusingItsReference()
    {
        var first = await RecordCustomerPaymentAsync("WIRE-0042");
        await new CancelCustomerPaymentCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider()).Handle(
            new CancelCustomerPaymentCommand(first.Value, _periodId, new DateOnly(2026, 1, 21), null), CancellationToken.None);

        Assert.True((await RecordCustomerPaymentAsync("WIRE-0042")).IsSuccess);
    }

    /// <summary>An advance and a normal payment share the same table and the same reference space for one customer.</summary>
    [Fact]
    public async Task ACustomerAdvance_AndANormalPayment_ShareTheSameReferenceSpace()
    {
        Assert.True((await RecordCustomerAdvanceAsync("WIRE-0042")).IsSuccess);

        var result = await RecordCustomerPaymentAsync("WIRE-0042");

        Assert.Equal("CustomerPayment.DuplicatePaymentReference", result.FirstError.Code);
    }

    [Fact]
    public async Task TwoAdvancesWithTheSameReference_AreRefused()
    {
        Assert.True((await RecordCustomerAdvanceAsync("WIRE-0042")).IsSuccess);

        var result = await RecordCustomerAdvanceAsync("wire 0042");

        Assert.Equal("CustomerAdvance.DuplicatePaymentReference", result.FirstError.Code);
    }

    // ------------------------------------------------------------------ supplier payments (the AP mirror)

    [Fact]
    public async Task TheSameReference_CannotBeRecordedTwiceForASupplier()
    {
        Assert.True((await RecordSupplierPaymentAsync("TXN-9")).IsSuccess);

        var result = await RecordSupplierPaymentAsync("txn 9");

        Assert.Equal("SupplierPayment.DuplicatePaymentReference", result.FirstError.Code);
        Assert.Equal(1, await _fixture.DbContext.SupplierPayments.CountAsync());
    }

    [Fact]
    public async Task ACancelledSupplierPayment_DoesNotBlockReusingItsReference()
    {
        var first = await RecordSupplierPaymentAsync("TXN-9");
        await new CancelSupplierPaymentCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider()).Handle(
            new CancelSupplierPaymentCommand(first.Value, _periodId, new DateOnly(2026, 1, 21), null), CancellationToken.None);

        Assert.True((await RecordSupplierPaymentAsync("TXN-9")).IsSuccess);
    }

    [Fact]
    public async Task ASupplierAdvance_AndANormalSupplierPayment_ShareTheSameReferenceSpace()
    {
        Assert.True((await SupplierAdvanceHandler().Handle(
            new RecordSupplierAdvanceCommand(_supplierId, _periodId, new DateOnly(2026, 1, 20), _cashId, _advanceId, 10m, null, "TXN-9"),
            CancellationToken.None)).IsSuccess);

        var result = await RecordSupplierPaymentAsync("TXN-9");

        Assert.Equal("SupplierPayment.DuplicatePaymentReference", result.FirstError.Code);
    }

    // ------------------------------------------------------------------ validators + the database index backstop

    [Fact]
    public void TheValidators_CapTheLengthOfTheReference()
    {
        var tooLong = new string('A', 65);

        Assert.False(new RecordCustomerPaymentCommandValidator().Validate(
            new RecordCustomerPaymentCommand(Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2026, 1, 1), Guid.NewGuid(), null,
                [new CustomerPaymentAllocationInput(Guid.NewGuid(), 1m)], tooLong)).IsValid);

        Assert.False(new RecordSupplierAdvanceCommandValidator().Validate(
            new RecordSupplierAdvanceCommand(Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2026, 1, 1), Guid.NewGuid(), Guid.NewGuid(), 1m, null, tooLong)).IsValid);
    }

    /// <summary>Two people recording the same wire at once both pass the handler's check; the index is what stops the second.</summary>
    [Fact]
    public async Task TheDatabase_RefusesADuplicateEvenWhenTheHandlerWasRaced()
    {
        Assert.True((await RecordCustomerPaymentAsync("WIRE-0042")).IsSuccess);

        var racer = CustomerPayment.Create(
            _ => "RCPT-RACE", _customerId, _periodId, new DateOnly(2026, 1, 20), _cashId,
            (await _fixture.DbContext.JournalEntries.AsNoTracking().FirstAsync()).Id, paymentReference: "wire 0042");
        _fixture.DbContext.CustomerPayments.Add(racer);

        await Assert.ThrowsAsync<UniqueConstraintViolationException>(() => _fixture.DbContext.SaveChangesAsync());
    }
}
