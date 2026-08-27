using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>One recorded human decision against a <see cref="WorkflowStepInstance"/> -- the generic
/// replacement for every per-module "XxxApproval" audit-trail entity this codebase used to hardcode
/// separately (spec §100). Multiple rows per step instance are expected under
/// <see cref="WorkflowApprovalMode.Parallel"/>, where several eligible approvers each cast one decision
/// toward the step's quorum.</summary>
public sealed class WorkflowStepDecision : AuditableEntity
{
    public Guid WorkflowStepInstanceId { get; private set; }

    public Guid ApproverEmployeeId { get; private set; }

    public WorkflowStepDecisionType Decision { get; private set; }

    public string? Comments { get; private set; }

    public DateTimeOffset DecidedAt { get; private set; }

    private WorkflowStepDecision()
    {
    }

    public static WorkflowStepDecision Create(
        Guid workflowStepInstanceId, Guid approverEmployeeId, WorkflowStepDecisionType decision, string? comments, DateTimeOffset decidedAt)
    {
        if (workflowStepInstanceId == Guid.Empty)
            throw new ArgumentException("Workflow step instance is required.", nameof(workflowStepInstanceId));

        if (approverEmployeeId == Guid.Empty)
            throw new ArgumentException("Approver is required.", nameof(approverEmployeeId));

        return new WorkflowStepDecision
        {
            WorkflowStepInstanceId = workflowStepInstanceId,
            ApproverEmployeeId = approverEmployeeId,
            Decision = decision,
            Comments = string.IsNullOrWhiteSpace(comments) ? null : comments.Trim(),
            DecidedAt = decidedAt
        };
    }
}
