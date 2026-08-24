using GreenLand.Application.Common.Specifications;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Rostering.Specifications;

public sealed class RosterRequirementsByOrgUnitSpec : BaseSpecification<RosterRequirement>
{
    public RosterRequirementsByOrgUnitSpec(Guid orgUnitId)
        : base(r => r.OrgUnitId == orgUnitId && r.IsActive)
    {
    }
}
