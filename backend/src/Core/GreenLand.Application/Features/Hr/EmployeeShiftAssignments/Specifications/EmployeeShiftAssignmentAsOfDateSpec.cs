using GreenLand.Application.Common.Specifications;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.EmployeeShiftAssignments.Specifications;

/// <summary>The shift assignment period that covers a given calendar date -- what the Attendance Engine
/// asks to find "what shift was this employee on" for any date, past or present, not just today.</summary>
public sealed class EmployeeShiftAssignmentAsOfDateSpec : BaseSpecification<EmployeeShiftAssignment>
{
    public EmployeeShiftAssignmentAsOfDateSpec(Guid employeeId, DateOnly date)
        : base(a => a.EmployeeId == employeeId && a.EffectiveFrom <= date && (a.EffectiveTo == null || a.EffectiveTo >= date))
    {
    }
}
