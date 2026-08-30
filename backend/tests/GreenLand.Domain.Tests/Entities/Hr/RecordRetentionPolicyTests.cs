using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Domain.Tests.Entities.Hr;

public class RecordRetentionPolicyTests
{
    [Fact]
    public void Create_SetsFieldsAndIsActive()
    {
        var effectiveFrom = new DateOnly(2026, 1, 1);

        var policy = RecordRetentionPolicy.Create(RecordRetentionCategory.EmployeeFile, null, effectiveFrom, 7);

        Assert.Equal(RecordRetentionCategory.EmployeeFile, policy.Category);
        Assert.Null(policy.FacilityId);
        Assert.Equal(effectiveFrom, policy.EffectiveFrom);
        Assert.Equal(7, policy.RetentionYears);
        Assert.True(policy.IsActive);
    }

    [Fact]
    public void Create_WithZeroOrNegativeRetentionYears_Throws()
    {
        Assert.Throws<ArgumentException>(() => RecordRetentionPolicy.Create(RecordRetentionCategory.EmployeeFile, null, new DateOnly(2026, 1, 1), 0));
        Assert.Throws<ArgumentException>(() => RecordRetentionPolicy.Create(RecordRetentionCategory.EmployeeFile, null, new DateOnly(2026, 1, 1), -1));
    }

    [Fact]
    public void Deactivate_SetsIsActiveFalse()
    {
        var policy = RecordRetentionPolicy.Create(RecordRetentionCategory.PayrollRecords, null, new DateOnly(2026, 1, 1), 5);

        policy.Deactivate();

        Assert.False(policy.IsActive);
    }

    [Fact]
    public void Activate_SetsIsActiveTrue()
    {
        var policy = RecordRetentionPolicy.Create(RecordRetentionCategory.PayrollRecords, null, new DateOnly(2026, 1, 1), 5);
        policy.Deactivate();

        policy.Activate();

        Assert.True(policy.IsActive);
    }
}
