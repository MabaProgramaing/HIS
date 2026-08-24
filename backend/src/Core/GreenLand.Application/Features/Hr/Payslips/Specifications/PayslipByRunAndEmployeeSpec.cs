using GreenLand.Application.Common.Specifications;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Payslips.Specifications;

public sealed class PayslipByRunAndEmployeeSpec : BaseSpecification<Payslip>
{
    public PayslipByRunAndEmployeeSpec(Guid payrollRunId, Guid employeeId)
        : base(p => p.PayrollRunId == payrollRunId && p.EmployeeId == employeeId)
    {
    }
}
