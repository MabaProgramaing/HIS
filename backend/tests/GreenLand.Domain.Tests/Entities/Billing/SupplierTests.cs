using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Domain.Tests.Entities.Billing;

public class SupplierTests
{
    [Fact]
    public void Create_StartsActive()
    {
        var supplier = Supplier.Create("SUP-1", "Acme Supplies", "ap@acme.test", 45);

        Assert.True(supplier.IsActive);
        Assert.Equal(45, supplier.PaymentTermsDays);
    }

    [Fact]
    public void Create_WithNegativePaymentTerms_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Supplier.Create("SUP-1", "Acme Supplies", null, -1));
    }

    [Fact]
    public void Deactivate_ThenReactivate_TogglesIsActive()
    {
        var supplier = Supplier.Create("SUP-1", "Acme Supplies", null, 0);

        supplier.Deactivate();
        Assert.False(supplier.IsActive);

        supplier.Reactivate();
        Assert.True(supplier.IsActive);
    }
}
