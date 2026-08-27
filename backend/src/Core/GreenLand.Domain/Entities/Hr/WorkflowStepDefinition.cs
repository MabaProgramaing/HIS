using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>One ordered step of a <see cref="WorkflowDefinition"/> -- who can decide it, how many of them
/// must agree, its SLA, and an optional condition that can skip/auto-approve/auto-reject it before any
/// human is asked. Immutable once its parent definition is <see cref="WorkflowDefinition.Activate"/>d
/// (added/removed only via <see cref="WorkflowDefinition.AddStep"/>/<see cref="WorkflowDefinition.RemoveStep"/>,
/// both of which guard on <c>!IsActive</c>).</summary>
public sealed class WorkflowStepDefinition : AuditableEntity
{
    private const int MaxMinApprovalsRequired = 20;

    public Guid WorkflowDefinitionId { get; private set; }

    public int StepOrder { get; private set; }

    public string Name { get; private set; } = null!;

    public WorkflowApprovalMode ApprovalMode { get; private set; }

    public int MinApprovalsRequired { get; private set; }

    public WorkflowApproverSourceType ApproverSourceType { get; private set; }

    public string? ApproverRoleCode { get; private set; }

    public Guid? ApproverUserId { get; private set; }

    public int? ManagerHierarchyLevel { get; private set; }

    public int? SlaHours { get; private set; }

    public string? ConditionJson { get; private set; }

    public WorkflowStepConditionEffect ConditionEffect { get; private set; }

    private WorkflowStepDefinition()
    {
    }

    public static WorkflowStepDefinition Create(
        Guid workflowDefinitionId,
        int stepOrder,
        string name,
        WorkflowApprovalMode approvalMode,
        int minApprovalsRequired,
        WorkflowApproverSourceType approverSourceType,
        string? approverRoleCode,
        Guid? approverUserId,
        int? managerHierarchyLevel,
        int? slaHours,
        string? conditionJson,
        WorkflowStepConditionEffect conditionEffect)
    {
        if (workflowDefinitionId == Guid.Empty)
            throw new ArgumentException("Workflow definition is required.", nameof(workflowDefinitionId));

        if (stepOrder <= 0)
            throw new ArgumentException("Step order must be greater than zero.", nameof(stepOrder));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Step name is required.", nameof(name));

        if (minApprovalsRequired is < 1 or > MaxMinApprovalsRequired)
            throw new ArgumentException($"Minimum approvals required must be between 1 and {MaxMinApprovalsRequired}.", nameof(minApprovalsRequired));

        if (approverSourceType == WorkflowApproverSourceType.Role && string.IsNullOrWhiteSpace(approverRoleCode))
            throw new ArgumentException("An approver role is required when the approver source is Role.", nameof(approverRoleCode));

        if (approverSourceType == WorkflowApproverSourceType.SpecificUser && (approverUserId is null || approverUserId == Guid.Empty))
            throw new ArgumentException("An approver employee is required when the approver source is SpecificUser.", nameof(approverUserId));

        if (approverSourceType == WorkflowApproverSourceType.ManagerHierarchy && managerHierarchyLevel is null or <= 0)
            throw new ArgumentException("A manager hierarchy level (1 = direct manager) is required when the approver source is ManagerHierarchy.", nameof(managerHierarchyLevel));

        if (slaHours is <= 0)
            throw new ArgumentException("SLA hours must be greater than zero when specified.", nameof(slaHours));

        return new WorkflowStepDefinition
        {
            WorkflowDefinitionId = workflowDefinitionId,
            StepOrder = stepOrder,
            Name = name.Trim(),
            ApprovalMode = approvalMode,
            MinApprovalsRequired = minApprovalsRequired,
            ApproverSourceType = approverSourceType,
            ApproverRoleCode = string.IsNullOrWhiteSpace(approverRoleCode) ? null : approverRoleCode.Trim(),
            ApproverUserId = approverUserId,
            ManagerHierarchyLevel = managerHierarchyLevel,
            SlaHours = slaHours,
            ConditionJson = string.IsNullOrWhiteSpace(conditionJson) ? null : conditionJson,
            ConditionEffect = conditionEffect
        };
    }
}
