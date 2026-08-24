using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.LeaveTypes.DTOs;

namespace GreenLand.Application.Features.Hr.LeaveTypes.Queries.ListLeaveTypes;

public sealed record ListLeaveTypesQuery(bool IncludeInactive = false)
    : IQuery<Result<IReadOnlyList<LeaveTypeDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:leave-types:read";
}
