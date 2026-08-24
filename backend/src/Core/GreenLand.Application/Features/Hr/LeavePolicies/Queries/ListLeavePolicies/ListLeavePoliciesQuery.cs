using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.LeavePolicies.DTOs;

namespace GreenLand.Application.Features.Hr.LeavePolicies.Queries.ListLeavePolicies;

public sealed record ListLeavePoliciesQuery(Guid? LeaveTypeId, bool IncludeInactive = false)
    : IQuery<Result<IReadOnlyList<LeavePolicyDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:leave-policies:read";
}
