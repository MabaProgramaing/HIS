using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.AttendanceAdjustments.DTOs;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.AttendanceAdjustments.Queries.ListAttendanceAdjustmentRequests;

public sealed record ListAttendanceAdjustmentRequestsQuery(
    Guid? EmployeeId = null, AttendanceAdjustmentStatus? Status = null, int PageNumber = 1, int PageSize = 20)
    : IQuery<Result<PagedResult<AttendanceAdjustmentRequestDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:attendance-adjustments:read";
}
