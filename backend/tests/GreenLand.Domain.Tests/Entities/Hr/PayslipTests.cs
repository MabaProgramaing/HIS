using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Domain.Tests.Entities.Hr;

public class PayslipTests
{
    [Fact]
    public void Create_WithCurrency_NormalizesToUpperInvariant()
    {
        var payslip = Payslip.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 5000m, "usd");

        Assert.Equal("USD", payslip.Currency);
    }

    [Fact]
    public void Create_WithNoCurrency_LeavesItNull()
    {
        var payslip = Payslip.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 5000m);

        Assert.Null(payslip.Currency);
    }
}
