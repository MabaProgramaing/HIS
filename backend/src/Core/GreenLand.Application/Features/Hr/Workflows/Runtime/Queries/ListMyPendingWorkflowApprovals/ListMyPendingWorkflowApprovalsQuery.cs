using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Workflows.Runtime.Queries.ListMyPendingWorkflowApprovals;

public sealed record ListMyPendingWorkflowApprovalsQuery : IQuery<Result<List<PendingWorkflowApprovalDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:workflows:access";
}
