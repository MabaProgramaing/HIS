using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.OnCall.DTOs;

namespace GreenLand.Application.Features.Hr.OnCall.Queries.ListOnCallAssignments;

public sealed record ListOnCallAssignmentsQuery(Guid? EmployeeId, Guid? OrgUnitId, DateOnly DateFrom, DateOnly DateTo)
    : IQuery<Result<List<OnCallAssignmentDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:on-call:read";
}
