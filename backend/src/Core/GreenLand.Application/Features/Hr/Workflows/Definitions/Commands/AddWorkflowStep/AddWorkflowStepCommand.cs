using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Workflows.Definitions.Commands.AddWorkflowStep;

public sealed record AddWorkflowStepCommand(
    Guid WorkflowDefinitionId,
    int StepOrder,
    string Name,
    WorkflowApprovalMode ApprovalMode,
    int MinApprovalsRequired,
    WorkflowApproverSourceType ApproverSourceType,
    string? ApproverRoleCode,
    Guid? ApproverUserId,
    int? ManagerHierarchyLevel,
    int? SlaHours,
    string? ConditionJson,
    WorkflowStepConditionEffect ConditionEffect) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:workflows:manage";
}
