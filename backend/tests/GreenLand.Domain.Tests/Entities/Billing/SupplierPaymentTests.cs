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

    [Fact]
    public void Create_WithUnappliedAmount_SetsAmountAndUnappliedAmountWithNoAllocations()
    {
        var payment = SupplierPayment.Create(
            id => $"PMT-{id:N}"[..8], Guid.NewGuid(), Guid.NewGuid(),
            DateOnly.FromDateTime(DateTime.UtcNow), Guid.NewGuid(), Guid.NewGuid(), unappliedAmount: 200m);

        Assert.Equal(200m, payment.Amount);
        Assert.Equal(200m, payment.UnappliedAmount);
        Assert.Empty(payment.Allocations);
    }

    [Fact]
    public void Create_WithNegativeUnappliedAmount_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SupplierPayment.Create(id => $"PMT-{id:N}"[..8], Guid.NewGuid(), Guid.NewGuid(),
                DateOnly.FromDateTime(DateTime.UtcNow), Guid.NewGuid(), Guid.NewGuid(), unappliedAmount: -1m));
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
