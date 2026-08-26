using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Domain.Tests.Entities.Billing;

public class SupplierPaymentTests
{
    private static SupplierPayment CreatePayment() =>
        SupplierPayment.Create(
            id => $"PMT-{id:N}"[..8], Guid.NewGuid(), Guid.NewGuid(),
            DateOnly.FromDateTime(DateTime.UtcNow), Guid.NewGuid(), Guid.NewGuid());

    [Fact]
    public void Create_ValidPayment_StartsWithZeroAmountAndNoAllocations()
    {
        var payment = CreatePayment();

        Assert.Equal(0m, payment.Amount);
        Assert.Equal(0m, payment.UnappliedAmount);
        Assert.Empty(payment.Allocations);
        Assert.False(string.IsNullOrWhiteSpace(payment.Number));
        Assert.Equal(SupplierPaymentStatus.Posted, payment.Status);
    }

    private static SupplierPayment CreateAdvance(decimal unappliedAmount = 200m) =>
        SupplierPayment.Create(
            id => $"PMT-{id:N}"[..8], Guid.NewGuid(), Guid.NewGuid(),
            DateOnly.FromDateTime(DateTime.UtcNow), Guid.NewGuid(), Guid.NewGuid(),
            unappliedAmount: unappliedAmount, advanceAccountId: Guid.NewGuid());

    [Fact]
    public void Create_WithUnappliedAmount_SetsAmountAndUnappliedAmountWithNoAllocations()
    {
        var payment = CreateAdvance();

        Assert.Equal(200m, payment.Amount);
        Assert.Equal(200m, payment.UnappliedAmount);
        Assert.Equal(200m, payment.RemainingCredit);
        Assert.Empty(payment.Allocations);
        Assert.Empty(payment.CreditApplications);
    }

    [Fact]
    public void Create_WithNegativeUnappliedAmount_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SupplierPayment.Create(id => $"PMT-{id:N}"[..8], Guid.NewGuid(), Guid.NewGuid(),
                DateOnly.FromDateTime(DateTime.UtcNow), Guid.NewGuid(), Guid.NewGuid(), unappliedAmount: -1m));
    }

    [Fact]
    public void Create_WithUnappliedAmountButNoAdvanceAccount_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            SupplierPayment.Create(id => $"PMT-{id:N}"[..8], Guid.NewGuid(), Guid.NewGuid(),
                DateOnly.FromDateTime(DateTime.UtcNow), Guid.NewGuid(), Guid.NewGuid(), unappliedAmount: 200m));
    }

    [Fact]
    public void ApplyCredit_WithinRemainingCredit_RecordsApplication()
    {
        var payment = CreateAdvance();
        var invoiceId = Guid.NewGuid();

        payment.ApplyCredit(invoiceId, 80m);

        Assert.Equal(120m, payment.RemainingCredit);
        var application = Assert.Single(payment.CreditApplications);
        Assert.Equal(invoiceId, application.PurchaseInvoiceId);
        Assert.Equal(80m, application.Amount);
        Assert.Equal(payment.Id, application.SupplierPaymentId);
    }

    [Fact]
    public void ApplyCredit_ExceedingRemainingCredit_Throws()
    {
        var payment = CreateAdvance();

        Assert.Throws<ArgumentOutOfRangeException>(() => payment.ApplyCredit(Guid.NewGuid(), 201m));
    }

    [Fact]
    public void Cancel_PaymentWithCreditApplied_Throws()
    {
        var payment = CreateAdvance();
        payment.ApplyCredit(Guid.NewGuid(), 50m);

        Assert.Throws<InvalidOperationException>(() => payment.Cancel());
    }

    [Fact]
    public void RefundCredit_WithinRemainingCredit_RecordsRefund()
    {
        var payment = CreateAdvance();
        var cashAccountId = Guid.NewGuid();

        payment.RefundCredit(cashAccountId, 80m);

        Assert.Equal(120m, payment.RemainingCredit);
        var refund = Assert.Single(payment.Refunds);
        Assert.Equal(cashAccountId, refund.CashAccountId);
        Assert.Equal(80m, refund.Amount);
        Assert.Equal(payment.Id, refund.SupplierPaymentId);
    }

    [Fact]
    public void RefundCredit_ExceedingRemainingCredit_Throws()
    {
        var payment = CreateAdvance();

        Assert.Throws<ArgumentOutOfRangeException>(() => payment.RefundCredit(Guid.NewGuid(), 201m));
    }

    [Fact]
    public void Cancel_PaymentWithRefundIssued_Throws()
    {
        var payment = CreateAdvance();
        payment.RefundCredit(Guid.NewGuid(), 50m);

        Assert.Throws<InvalidOperationException>(() => payment.Cancel());
    }

    [Fact]
    public void Create_WithEmptyJournalEntryId_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            SupplierPayment.Create(id => $"PMT-{id:N}"[..8], Guid.NewGuid(), Guid.NewGuid(),
                DateOnly.FromDateTime(DateTime.UtcNow), Guid.NewGuid(), Guid.Empty));
    }

    [Fact]
    public void AddAllocation_MultipleInvoices_SumsIntoTotalAmount()
    {
        var payment = CreatePayment();

        payment.AddAllocation(Guid.NewGuid(), 120m);
        payment.AddAllocation(Guid.NewGuid(), 180m);

        Assert.Equal(300m, payment.Amount);
        Assert.Equal(2, payment.Allocations.Count);
    }

    [Fact]
    public void AddAllocation_SameInvoiceTwice_Throws()
    {
        var payment = CreatePayment();
        var invoiceId = Guid.NewGuid();
        payment.AddAllocation(invoiceId, 100m);

        Assert.Throws<ArgumentException>(() => payment.AddAllocation(invoiceId, 50m));
    }

    [Fact]
    public void Cancel_PostedPayment_TransitionsToCancelled()
    {
        var payment = CreatePayment();

        payment.Cancel();

        Assert.Equal(SupplierPaymentStatus.Cancelled, payment.Status);
    }

    [Fact]
    public void Cancel_AlreadyCancelledPayment_Throws()
    {
        var payment = CreatePayment();
        payment.Cancel();

        Assert.Throws<InvalidOperationException>(() => payment.Cancel());
    }
}
