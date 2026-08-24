using GreenLand.Application.Common.Specifications;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.EmployeeShiftAssignments.Specifications;

public sealed class EmployeeShiftAssignmentOpenSpec : BaseSpecification<EmployeeShiftAssignment>
{
    public EmployeeShiftAssignmentOpenSpec(Guid employeeId)
        : base(a => a.EmployeeId == employeeId && a.EffectiveTo == null)
    {
    }
}
