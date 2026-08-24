using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.LeaveRequests.DTOs;

namespace GreenLand.Application.Features.Hr.LeaveRequests.Queries.GetLeaveRequestById;

public sealed record GetLeaveRequestByIdQuery(Guid Id) : IQuery<Result<LeaveRequestDto>>, IRequirePermission
{
    public string PermissionCode => "hr:leave-requests:read";
}
