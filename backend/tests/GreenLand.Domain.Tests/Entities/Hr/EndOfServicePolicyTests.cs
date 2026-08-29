using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Domain.Tests.Entities.Hr;

public class EndOfServicePolicyTests
{
    [Fact]
    public void Create_SetsEffectiveFromAndIsActive()
    {
        var effectiveFrom = new DateOnly(2026, 1, 1);

        var policy = EndOfServicePolicy.Create(null, effectiveFrom, 21m);

        Assert.Equal(effectiveFrom, policy.EffectiveFrom);
        Assert.True(policy.IsActive);
    }

    [Fact]
    public void Create_WithZeroOrNegativeDaysPerYear_Throws()
    {
        Assert.Throws<ArgumentException>(() => EndOfServicePolicy.Create(null, new DateOnly(2026, 1, 1), 0m));
    }

    [Fact]
    public void Deactivate_SetsIsActiveFalse()
    {
        var policy = EndOfServicePolicy.Create(null, new DateOnly(2026, 1, 1), 21m);

        policy.Deactivate();

        Assert.False(policy.IsActive);
    }
}
