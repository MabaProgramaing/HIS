using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Domain.Tests.Entities.Hr;

public class SchedulingPolicyTests
{
    [Fact]
    public void Create_SetsEffectiveFromAndIsActive()
    {
        var effectiveFrom = new DateOnly(2026, 1, 1);

        var policy = SchedulingPolicy.Create(null, effectiveFrom, 11m, 6);

        Assert.Equal(effectiveFrom, policy.EffectiveFrom);
        Assert.True(policy.IsActive);
        Assert.Equal(11m, policy.MinimumRestHours);
        Assert.Equal(6, policy.MaxConsecutiveDays);
    }

    [Fact]
    public void Create_WithZeroOrNegativeMinimumRestHours_Throws()
    {
        Assert.Throws<ArgumentException>(() => SchedulingPolicy.Create(null, new DateOnly(2026, 1, 1), 0m, 6));
    }

    [Fact]
    public void Create_WithZeroOrNegativeMaxConsecutiveDays_Throws()
    {
        Assert.Throws<ArgumentException>(() => SchedulingPolicy.Create(null, new DateOnly(2026, 1, 1), 11m, 0));
    }

    [Fact]
    public void Deactivate_SetsIsActiveFalse()
    {
        var policy = SchedulingPolicy.Create(null, new DateOnly(2026, 1, 1), 11m, 6);

        policy.Deactivate();

        Assert.False(policy.IsActive);
    }
}
