using GreenLand.Application.Common.Specifications;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.CostCenters.Specifications;

public sealed class CostCenterByCodeSpec : BaseSpecification<CostCenter>
{
    public CostCenterByCodeSpec(string code) : base(c => c.Code == code)
    {
    }
}
