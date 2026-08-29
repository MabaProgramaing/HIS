using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Domain.Tests.Entities.Billing;

public class SalesTargetTests
{
    [Fact]
    public void Create_ValidTarget_SetsAllFields()
    {
        var salespersonId = Guid.NewGuid();
        var fiscalPeriodId = Guid.NewGuid();

        var target = SalesTarget.Create(salespersonId, fiscalPeriodId, 10000m);

        Assert.Equal(salespersonId, target.SalespersonId);
        Assert.Equal(fiscalPeriodId, target.FiscalPeriodId);
        Assert.Equal(10000m, target.TargetAmount);
    }

    [Fact]
    public void Create_EmptySalespersonId_Throws() =>
        Assert.Throws<ArgumentException>(() => SalesTarget.Create(Guid.Empty, Guid.NewGuid(), 10000m));

    [Fact]
    public void Create_EmptyFiscalPeriodId_Throws() =>
        Assert.Throws<ArgumentException>(() => SalesTarget.Create(Guid.NewGuid(), Guid.Empty, 10000m));

    [Fact]
    public void Create_ZeroTargetAmount_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => SalesTarget.Create(Guid.NewGuid(), Guid.NewGuid(), 0m));

    [Fact]
    public void Create_NegativeTargetAmount_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => SalesTarget.Create(Guid.NewGuid(), Guid.NewGuid(), -1m));
}
