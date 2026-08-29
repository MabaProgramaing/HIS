using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.SchedulingPolicies.DTOs;

namespace GreenLand.Application.Features.Hr.SchedulingPolicies.Queries.ListSchedulingPolicies;

public sealed record ListSchedulingPoliciesQuery(Guid? FacilityId = null, bool IncludeInactive = false)
    : IQuery<Result<IReadOnlyList<SchedulingPolicyDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:scheduling-policies:read";
}
