using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Domain.Tests.Entities.Hr;

public class LeavePolicyTests
{
    [Fact]
    public void Create_SetsEffectiveFromAndIsActive()
    {
        var effectiveFrom = new DateOnly(2026, 1, 1);

        var policy = CreateValidPolicy(effectiveFrom);

        Assert.Equal(effectiveFrom, policy.EffectiveFrom);
        Assert.True(policy.IsActive);
    }

    [Fact]
    public void Create_WithNegativeAnnualEntitlement_Throws()
    {
        Assert.Throws<ArgumentException>(() => LeavePolicy.Create(
            Guid.NewGuid(), new DateOnly(2026, 1, 1), null, null, null, null,
            -1m, AccrualFrequency.Annual, 0m, false, null, null, null, false, null, null, null, false, false, null, false, null));
    }

    [Fact]
    public void Create_WithMinRequestDaysExceedingMax_Throws()
    {
        Assert.Throws<ArgumentException>(() => LeavePolicy.Create(
            Guid.NewGuid(), new DateOnly(2026, 1, 1), null, null, null, null,
            10m, AccrualFrequency.Annual, 0m, false, null, 5m, 3m, false, null, null, null, false, false, null, false, null));
    }

    [Fact]
    public void Deactivate_SetsIsActiveFalse()
    {
        var policy = CreateValidPolicy(new DateOnly(2026, 1, 1));

        policy.Deactivate();

        Assert.False(policy.IsActive);
    }

    private static LeavePolicy CreateValidPolicy(DateOnly effectiveFrom) => LeavePolicy.Create(
        Guid.NewGuid(), effectiveFrom, null, null, null, null,
        10m, AccrualFrequency.Monthly, 0.83m, false, null, null, null, false, null, null, null, false, false, null, false, null);
}
