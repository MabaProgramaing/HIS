using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.StaffingPools.DTOs;

namespace GreenLand.Application.Features.Hr.StaffingPools.Queries.ListEligibleForDepartment;

/// <summary>
/// The real, valuable query spec §163 asks for: given a <see cref="Domain.Entities.Hr.StaffingPool"/> and a
/// target department, which of the pool's active members are actually eligible to float there right now --
/// active membership, the department being one of the pool's configured eligible departments, and the
/// member's real <see cref="Domain.Entities.Hr.EmployeeCompetency"/>/<see cref="Domain.Entities.Hr.Credential"/>
/// records satisfying whatever the department's positions actually require. See
/// <see cref="ListEligibleForDepartmentQueryHandler"/> for exactly which existing requirement sources this
/// reuses -- there is no separate, parallel eligibility-rule engine here.
/// </summary>
public sealed record ListEligibleForDepartmentQuery(Guid StaffingPoolId, Guid OrgUnitId)
    : IQuery<Result<StaffingPoolEligibilityResultDto>>, IRequirePermission
{
    public string PermissionCode => "hr:staffing-pools:read";
}
