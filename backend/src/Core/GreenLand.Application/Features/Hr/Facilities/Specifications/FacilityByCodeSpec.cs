using GreenLand.Application.Common.Specifications;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Facilities.Specifications;

public sealed class FacilityByCodeSpec : BaseSpecification<Facility>
{
    public FacilityByCodeSpec(string code) : base(f => f.Code == code)
    {
    }
}
