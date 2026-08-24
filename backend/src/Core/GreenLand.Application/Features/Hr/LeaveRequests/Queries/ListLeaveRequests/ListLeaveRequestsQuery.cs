using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.LeaveRequests.DTOs;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.LeaveRequests.Queries.ListLeaveRequests;

public sealed record ListLeaveRequestsQuery(Guid? EmployeeId, LeaveRequestStatus? Status, int PageNumber, int PageSize)
    : IQuery<Result<PagedResult<LeaveRequestDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:leave-requests:read";
}
