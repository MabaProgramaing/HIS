using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.EmployeeShiftAssignments.DTOs;

namespace GreenLand.Application.Features.Hr.EmployeeShiftAssignments.Queries.ListEmployeeShiftAssignments;

public sealed record ListEmployeeShiftAssignmentsQuery(Guid EmployeeId) : IQuery<Result<List<EmployeeShiftAssignmentDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:shifts:read";
}
