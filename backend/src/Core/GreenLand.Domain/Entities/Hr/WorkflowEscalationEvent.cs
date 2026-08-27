using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// Append-only audit record of one SLA breach on a <see cref="WorkflowStepInstance"/>, raised by
/// <c>IWorkflowRuntime.EvaluateSlaBreachesAsync</c>. This pass only records that the breach happened and
/// marks the step <see cref="WorkflowStepStatus.Escalated"/> -- actually re-routing the step or notifying
/// anyone is out of scope here; a later Escalation Engine + Notification Engine phase (spec §102-103)
/// consumes this table to do that.
/// </summary>
public sealed class WorkflowEscalationEvent : AuditableEntity
{
    public Guid WorkflowStepInstanceId { get; private set; }

    public DateTimeOffset EscalatedAt { get; private set; }

    public string Reason { get; private set; } = null!;

    private WorkflowEscalationEvent()
    {
    }

    public static WorkflowEscalationEvent Create(Guid workflowStepInstanceId, DateTimeOffset escalatedAt, string reason)
    {
        if (workflowStepInstanceId == Guid.Empty)
            throw new ArgumentException("Workflow step instance is required.", nameof(workflowStepInstanceId));

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("A reason is required.", nameof(reason));

        return new WorkflowEscalationEvent
        {
            WorkflowStepInstanceId = workflowStepInstanceId,
            EscalatedAt = escalatedAt,
            Reason = reason.Trim()
        };
    }
}
