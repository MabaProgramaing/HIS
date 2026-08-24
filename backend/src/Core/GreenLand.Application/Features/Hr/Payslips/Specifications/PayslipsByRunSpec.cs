using GreenLand.Application.Common.Specifications;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Payslips.Specifications;

public sealed class PayslipsByRunSpec : BaseSpecification<Payslip>
{
    public PayslipsByRunSpec(Guid payrollRunId) : base(p => p.PayrollRunId == payrollRunId)
    {
    }
}
