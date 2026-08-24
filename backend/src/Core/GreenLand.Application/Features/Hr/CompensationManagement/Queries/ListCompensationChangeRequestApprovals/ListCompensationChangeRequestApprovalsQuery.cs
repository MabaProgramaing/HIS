using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.CompensationManagement.DTOs;

namespace GreenLand.Application.Features.Hr.CompensationManagement.Queries.ListCompensationChangeRequestApprovals;

public sealed record ListCompensationChangeRequestApprovalsQuery(Guid CompensationChangeRequestId)
    : IQuery<Result<List<CompensationChangeRequestApprovalDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:compensation:read";
}
