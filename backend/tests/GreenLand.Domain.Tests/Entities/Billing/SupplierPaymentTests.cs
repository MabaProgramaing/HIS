using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Domain.Tests.Entities.Billing;

public class SupplierPaymentTests
{
    private static SupplierPayment CreatePayment(decimal amount = 100m) =>
        SupplierPayment.Create(
            id => $"PMT-{id:N}"[..8], Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            DateOnly.FromDateTime(DateTime.UtcNow), Guid.NewGuid(), amount, Guid.NewGuid());

    [Fact]
    public void Create_ValidPayment_Succeeds()
    {
        var payment = CreatePayment(300m);

        Assert.Equal(300m, payment.Amount);
        Assert.False(string.IsNullOrWhiteSpace(payment.Number));
    }

    [Fact]
    public void Create_WithZeroAmount_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SupplierPayment.Create(id => $"PMT-{id:N}"[..8], Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
                DateOnly.FromDateTime(DateTime.UtcNow), Guid.NewGuid(), 0m, Guid.NewGuid()));
    }

    [Fact]
    public void Create_WithEmptyJournalEntryId_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            SupplierPayment.Create(id => $"PMT-{id:N}"[..8], Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
                DateOnly.FromDateTime(DateTime.UtcNow), Guid.NewGuid(), 100m, Guid.Empty));
    }
}
