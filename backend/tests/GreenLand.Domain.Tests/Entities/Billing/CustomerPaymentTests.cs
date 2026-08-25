using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Domain.Tests.Entities.Billing;

public class CustomerPaymentTests
{
    private static CustomerPayment CreatePayment(decimal amount = 100m) =>
        CustomerPayment.Create(
            id => $"RCPT-{id:N}"[..8], Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            DateOnly.FromDateTime(DateTime.UtcNow), Guid.NewGuid(), amount, Guid.NewGuid());

    [Fact]
    public void Create_ValidPayment_Succeeds()
    {
        var payment = CreatePayment(250m);

        Assert.Equal(250m, payment.Amount);
        Assert.False(string.IsNullOrWhiteSpace(payment.Number));
    }

    [Fact]
    public void Create_WithZeroAmount_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            CustomerPayment.Create(id => $"RCPT-{id:N}"[..8], Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
                DateOnly.FromDateTime(DateTime.UtcNow), Guid.NewGuid(), 0m, Guid.NewGuid()));
    }

    [Fact]
    public void Create_WithEmptyJournalEntryId_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            CustomerPayment.Create(id => $"RCPT-{id:N}"[..8], Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
                DateOnly.FromDateTime(DateTime.UtcNow), Guid.NewGuid(), 100m, Guid.Empty));
    }
}
