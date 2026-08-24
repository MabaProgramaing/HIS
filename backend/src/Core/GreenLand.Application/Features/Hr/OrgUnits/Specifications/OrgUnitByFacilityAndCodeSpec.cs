using GreenLand.Application.Common.Specifications;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.OrgUnits.Specifications;

public sealed class OrgUnitByFacilityAndCodeSpec : BaseSpecification<OrgUnit>
{
    public OrgUnitByFacilityAndCodeSpec(Guid facilityId, string code)
        : base(u => u.FacilityId == facilityId && u.Code == code)
    {
    }
}
