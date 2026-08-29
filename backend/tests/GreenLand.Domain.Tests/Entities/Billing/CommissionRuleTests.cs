using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Domain.Tests.Entities.Billing;

public class CommissionRuleTests
{
    [Fact]
    public void Create_ValidRule_SetsAllFields()
    {
        var salespersonId = Guid.NewGuid();

        var rule = CommissionRule.Create(salespersonId, 10000m, 8m);

        Assert.Equal(salespersonId, rule.SalespersonId);
        Assert.Equal(10000m, rule.MinimumRevenue);
        Assert.Equal(8m, rule.CommissionPercentage);
    }

    [Fact]
    public void Create_ZeroMinimumRevenue_IsAllowed()
    {
        var rule = CommissionRule.Create(Guid.NewGuid(), 0m, 5m);

        Assert.Equal(0m, rule.MinimumRevenue);
    }

    [Fact]
    public void Create_EmptySalespersonId_Throws() =>
        Assert.Throws<ArgumentException>(() => CommissionRule.Create(Guid.Empty, 10000m, 8m));

    [Fact]
    public void Create_NegativeMinimumRevenue_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => CommissionRule.Create(Guid.NewGuid(), -1m, 8m));

    [Fact]
    public void Create_NegativeCommissionPercentage_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => CommissionRule.Create(Guid.NewGuid(), 10000m, -1m));

    [Fact]
    public void Create_CommissionPercentageOverOneHundred_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => CommissionRule.Create(Guid.NewGuid(), 10000m, 101m));
}
