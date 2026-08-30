using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Domain.Tests.Entities.Hr;

/// <summary>First-ever coverage for this entity -- previously untested. Focused on
/// <see cref="LeaveType.IsUsedForLateArrivalDeduction"/> (the flag <c>PayrollCalculationRunner</c>'s
/// late-arrival deduction resolves against), not a full backfill of every pre-existing member.</summary>
public class LeaveTypeTests
{
    [Fact]
    public void Create_Default_IsNotUsedForLateArrivalDeduction()
    {
        var leaveType = LeaveType.Create("ANNUAL", "Annual Leave", isPaid: true);

        Assert.False(leaveType.IsUsedForLateArrivalDeduction);
    }

    [Fact]
    public void Create_WithLateArrivalDeductionFlag_SetsIt()
    {
        var leaveType = LeaveType.Create("ANNUAL", "Annual Leave", isPaid: true, isUsedForLateArrivalDeduction: true);

        Assert.True(leaveType.IsUsedForLateArrivalDeduction);
    }

    [Fact]
    public void Update_ChangesLateArrivalDeductionFlag()
    {
        var leaveType = LeaveType.Create("ANNUAL", "Annual Leave", isPaid: true);

        leaveType.Update("Annual Leave", isPaid: true, arabicName: null, isUsedForLateArrivalDeduction: true);

        Assert.True(leaveType.IsUsedForLateArrivalDeduction);
    }
}
