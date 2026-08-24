using GreenLand.Application.Common.Specifications;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Payslips.Specifications;

public sealed class PayslipLinesByPayslipSpec : BaseSpecification<PayslipLine>
{
    public PayslipLinesByPayslipSpec(Guid payslipId) : base(l => l.PayslipId == payslipId)
    {
    }
}
