using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Privileges.DTOs;

namespace GreenLand.Application.Features.Hr.Privileges.Queries.ListPrivilegeApprovals;

public sealed record ListPrivilegeApprovalsQuery(Guid PrivilegeRequestId) : IQuery<Result<List<PrivilegeApprovalDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:privileges:read";
}
