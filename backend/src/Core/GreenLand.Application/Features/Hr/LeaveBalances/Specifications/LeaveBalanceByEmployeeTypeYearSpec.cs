using GreenLand.Application.Common.Specifications;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.LeaveBalances.Specifications;

public sealed class LeaveBalanceByEmployeeTypeYearSpec : BaseSpecification<LeaveBalance>
{
    public LeaveBalanceByEmployeeTypeYearSpec(Guid employeeId, Guid leaveTypeId, int policyYear)
        : base(b => b.EmployeeId == employeeId && b.LeaveTypeId == leaveTypeId && b.PolicyYear == policyYear)
    {
    }
}
