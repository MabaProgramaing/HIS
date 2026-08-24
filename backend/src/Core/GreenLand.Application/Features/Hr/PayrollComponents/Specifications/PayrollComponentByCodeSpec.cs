using GreenLand.Application.Common.Specifications;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.PayrollComponents.Specifications;

public sealed class PayrollComponentByCodeSpec : BaseSpecification<PayrollComponent>
{
    public PayrollComponentByCodeSpec(string code) : base(c => c.Code == code)
    {
    }
}
