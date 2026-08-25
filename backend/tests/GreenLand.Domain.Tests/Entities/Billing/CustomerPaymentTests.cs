using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Domain.Tests.Entities.Billing;

public class CustomerPaymentTests
{
    private static CustomerPayment CreatePayment() =>
        CustomerPayment.Create(
            id => $"RCPT-{id:N}"[..8], Guid.NewGuid(), Guid.NewGuid(),
            DateOnly.FromDateTime(DateTime.UtcNow), Guid.NewGuid(), Guid.NewGuid());

    [Fact]
    public void Create_ValidPayment_StartsWithZeroAmountAndNoAllocations()
    {
        var payment = CreatePayment();

        Assert.Equal(0m, payment.Amount);
        Assert.Equal(0m, payment.UnappliedAmount);
        Assert.Empty(payment.Allocations);
        Assert.False(string.IsNullOrWhiteSpace(payment.Number));
        Assert.Equal(CustomerPaymentStatus.Posted, payment.Status);
    }

    [Fact]
    public void Create_WithUnappliedAmount_SetsAmountAndUnappliedAmountWithNoAllocations()
    {
        var payment = CustomerPayment.Create(
            id => $"RCPT-{id:N}"[..8], Guid.NewGuid(), Guid.NewGuid(),
            DateOnly.FromDateTime(DateTime.UtcNow), Guid.NewGuid(), Guid.NewGuid(), unappliedAmount: 300m);

        Assert.Equal(300m, payment.Amount);
        Assert.Equal(300m, payment.UnappliedAmount);
        Assert.Empty(payment.Allocations);
    }

    [Fact]
    public void Create_WithNegativeUnappliedAmount_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            CustomerPayment.Create(id => $"RCPT-{id:N}"[..8], Guid.NewGuid(), Guid.NewGuid(),
                DateOnly.FromDateTime(DateTime.UtcNow), Guid.NewGuid(), Guid.NewGuid(), unappliedAmount: -1m));
    }

    [Fact]
    public void AddAllocation_OnPaymentWithUnappliedAmount_AddsOnTopOfIt()
    {
        var payment = CustomerPayment.Create(
            id => $"RCPT-{id:N}"[..8], Guid.NewGuid(), Guid.NewGuid(),
            DateOnly.FromDateTime(DateTime.UtcNow), Guid.NewGuid(), Guid.NewGuid(), unappliedAmount: 300m);

        payment.AddAllocation(Guid.NewGuid(), 100m);

        Assert.Equal(400m, payment.Amount);
        Assert.Equal(300m, payment.UnappliedAmount);
        Assert.Single(payment.Allocations);
    }

    [Fact]
    public void Create_WithEmptyJournalEntryId_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            CustomerPayment.Create(id => $"RCPT-{id:N}"[..8], Guid.NewGuid(), Guid.NewGuid(),
                DateOnly.FromDateTime(DateTime.UtcNow), Guid.NewGuid(), Guid.Empty));
    }

    [Fact]
    public void AddAllocation_SingleInvoice_AccumulatesAmount()
    {
        var payment = CreatePayment();
        var invoiceId = Guid.NewGuid();

        payment.AddAllocation(invoiceId, 250m);

        Assert.Equal(250m, payment.Amount);
        var allocation = Assert.Single(payment.Allocations);
        Assert.Equal(invoiceId, allocation.SalesInvoiceId);
        Assert.Equal(250m, allocation.Amount);
        Assert.Equal(payment.Id, allocation.CustomerPaymentId);
    }

    [Fact]
    public void AddAllocation_MultipleInvoices_SumsIntoTotalAmount()
    {
        var payment = CreatePayment();

        payment.AddAllocation(Guid.NewGuid(), 100m);
        payment.AddAllocation(Guid.NewGuid(), 150m);

        Assert.Equal(250m, payment.Amount);
        Assert.Equal(2, payment.Allocations.Count);
    }

    [Fact]
    public void AddAllocation_ZeroAmount_Throws()
    {
        var payment = CreatePayment();

        Assert.Throws<ArgumentOutOfRangeException>(() => payment.AddAllocation(Guid.NewGuid(), 0m));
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

        Assert.Equal(CustomerPaymentStatus.Cancelled, payment.Status);
    }

    [Fact]
    public void Cancel_AlreadyCancelledPayment_Throws()
    {
        var payment = CreatePayment();
        payment.Cancel();

        Assert.Throws<InvalidOperationException>(() => payment.Cancel());
    }
}
