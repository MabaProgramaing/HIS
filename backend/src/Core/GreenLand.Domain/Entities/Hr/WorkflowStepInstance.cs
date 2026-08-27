using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>One concrete pass through a <see cref="WorkflowStepDefinition"/> for a given <see cref="WorkflowInstance"/>.
/// <see cref="StepOrder"/> is snapshotted from the definition at creation time for stable ordering/display
/// even if the definition is later replaced. A step created already-resolved by its condition
/// (<see cref="WorkflowStepStatus.Skipped"/> or an auto-approved/auto-rejected outcome) is created and
/// completed in the same call -- see <c>WorkflowRuntimeService.EnterStepAsync</c>.</summary>
public sealed class WorkflowStepInstance : AuditableEntity
{
    public Guid WorkflowInstanceId { get; private set; }

    public Guid WorkflowStepDefinitionId { get; private set; }

    public int StepOrder { get; private set; }

    public WorkflowStepStatus Status { get; private set; }

    public DateTimeOffset EnteredAt { get; private set; }

    public DateTimeOffset? SlaDueAt { get; private set; }

    public DateTimeOffset? CompletedAt { get; private set; }

    /// <summary>Set only via an explicit admin <c>ReassignWorkflowStepCommand</c>. When set, this is the ONLY
    /// eligible decider for this step instance regardless of the step definition's configured
    /// <see cref="WorkflowStepDefinition.ApproverSourceType"/>.</summary>
    public Guid? OverrideApproverEmployeeId { get; private set; }

    private WorkflowStepInstance()
    {
    }

    public static WorkflowStepInstance Create(
        Guid workflowInstanceId, Guid workflowStepDefinitionId, int stepOrder, DateTimeOffset enteredAt, DateTimeOffset? slaDueAt)
    {
        if (workflowInstanceId == Guid.Empty)
            throw new ArgumentException("Workflow instance is required.", nameof(workflowInstanceId));

        if (workflowStepDefinitionId == Guid.Empty)
            throw new ArgumentException("Workflow step definition is required.", nameof(workflowStepDefinitionId));

        if (stepOrder <= 0)
            throw new ArgumentException("Step order must be greater than zero.", nameof(stepOrder));

        return new WorkflowStepInstance
        {
            WorkflowInstanceId = workflowInstanceId,
            WorkflowStepDefinitionId = workflowStepDefinitionId,
            StepOrder = stepOrder,
            Status = WorkflowStepStatus.Pending,
            EnteredAt = enteredAt,
            SlaDueAt = slaDueAt
        };
    }

    public void MarkSkipped(DateTimeOffset completedAt)
    {
        if (Status != WorkflowStepStatus.Pending)
            throw new InvalidOperationException("Only a pending step can be skipped.");

        Status = WorkflowStepStatus.Skipped;
        CompletedAt = completedAt;
    }

    /// <summary>Also allowed from <see cref="WorkflowStepStatus.Escalated"/> -- escalation (spec §103) only
    /// flags that the SLA elapsed, it never removes the step from being decided. Without this, an escalated
    /// step could never be approved/rejected/reassigned again by anyone, permanently stranding the
    /// workflow instance -- the opposite of what escalation is meant to achieve.</summary>
    public void MarkApproved(DateTimeOffset completedAt)
    {
        if (Status is not (WorkflowStepStatus.Pending or WorkflowStepStatus.Escalated))
            throw new InvalidOperationException("Only a pending or escalated step can be approved.");

        Status = WorkflowStepStatus.Approved;
        CompletedAt = completedAt;
    }

    public void MarkRejected(DateTimeOffset completedAt)
    {
        if (Status is not (WorkflowStepStatus.Pending or WorkflowStepStatus.Escalated))
            throw new InvalidOperationException("Only a pending or escalated step can be rejected.");

        Status = WorkflowStepStatus.Rejected;
        CompletedAt = completedAt;
    }

    public void MarkEscalated()
    {
        if (Status != WorkflowStepStatus.Pending)
            throw new InvalidOperationException("Only a pending step can be escalated.");

        Status = WorkflowStepStatus.Escalated;
    }

    public void Reassign(Guid newApproverEmployeeId)
    {
        if (Status is not (WorkflowStepStatus.Pending or WorkflowStepStatus.Escalated))
            throw new InvalidOperationException("Only a pending or escalated step can be reassigned.");

        if (newApproverEmployeeId == Guid.Empty)
            throw new ArgumentException("A new approver employee is required.", nameof(newApproverEmployeeId));

        OverrideApproverEmployeeId = newApproverEmployeeId;
    }
}
