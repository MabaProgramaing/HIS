using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Overtime.DTOs;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Overtime.Queries.ListOvertimeRequests;

public sealed record ListOvertimeRequestsQuery(Guid? EmployeeId, OvertimeStatus? Status)
    : IQuery<Result<List<OvertimeRequestDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:overtime:read";
}
