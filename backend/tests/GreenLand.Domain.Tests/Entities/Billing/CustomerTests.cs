using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Domain.Tests.Entities.Billing;

public class CustomerTests
{
    [Fact]
    public void Create_StartsActive()
    {
        var customer = Customer.Create("CUST-1", "Acme Corp", "billing@acme.test", 5000m, 30);

        Assert.True(customer.IsActive);
        Assert.Equal(5000m, customer.CreditLimit);
        Assert.Equal(30, customer.PaymentTermsDays);
    }

    [Fact]
    public void Create_WithNegativeCreditLimit_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Customer.Create("CUST-1", "Acme Corp", null, -1m, 30));
    }

    [Fact]
    public void Create_WithNegativePaymentTerms_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Customer.Create("CUST-1", "Acme Corp", null, 0m, -1));
    }

    [Fact]
    public void Deactivate_ThenReactivate_TogglesIsActive()
    {
        var customer = Customer.Create("CUST-1", "Acme Corp", null, 0m, 0);

        customer.Deactivate();
        Assert.False(customer.IsActive);

        customer.Reactivate();
        Assert.True(customer.IsActive);
    }
}
