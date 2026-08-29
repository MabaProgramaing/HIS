using GreenLand.Application.Common.Specifications;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.HrRequestTypes.Specifications;

public sealed class HrRequestTypeByCodeSpec : BaseSpecification<HrRequestType>
{
    public HrRequestTypeByCodeSpec(string code) : base(t => t.Code == code)
    {
    }
}
