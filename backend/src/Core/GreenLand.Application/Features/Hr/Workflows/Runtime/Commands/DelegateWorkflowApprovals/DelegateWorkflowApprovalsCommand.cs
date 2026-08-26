using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Workflows.Runtime.Commands.DelegateWorkflowApprovals;

public sealed record DelegateWorkflowApprovalsCommand(Guid DelegateEmployeeId, DateOnly StartDate, DateOnly EndDate, string? Reason)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:workflows:access";
}
