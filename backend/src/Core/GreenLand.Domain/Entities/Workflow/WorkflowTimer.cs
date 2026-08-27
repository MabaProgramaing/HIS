using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Workflow;

/// <summary>
/// A durable timer row (spec §24, SWF-NFR-002): step delays, SLA reminders and escalations are
/// persisted and fired by a polling hosted service that claims due rows by moving them
/// Scheduled → Dispatched, so multiple nodes never double-fire the same timer.
/// </summary>
public sealed class WorkflowTimer : AuditableEntity
{
    public Guid WorkflowInstanceId { get; private set; }

    public Guid? StepInstanceId { get; private set; }

    public Guid? TaskId { get; private set; }

    public WorkflowTimerType TimerType { get; private set; }

    public WorkflowTimerStatus Status { get; private set; }

    public DateTimeOffset DueAt { get; private set; }

    public DateTimeOffset? FiredAt { get; private set; }

    /// <summary>Resolution snapshot the dispatcher needs at fire time (e.g. escalation target user ids), as JSON.</summary>
    public string? PayloadJson { get; private set; }

    private WorkflowTimer()
    {
    }

    public static WorkflowTimer Create(
        Guid workflowInstanceId,
        WorkflowTimerType timerType,
        DateTimeOffset dueAt,
        Guid? stepInstanceId = null,
        Guid? taskId = null,
        string? payloadJson = null)
    {
        if (workflowInstanceId == Guid.Empty)
            throw new ArgumentException("Workflow instance id is required.", nameof(workflowInstanceId));

        return new WorkflowTimer
        {
            WorkflowInstanceId = workflowInstanceId,
            StepInstanceId = stepInstanceId,
            TaskId = taskId,
            TimerType = timerType,
            Status = WorkflowTimerStatus.Scheduled,
            DueAt = dueAt,
            PayloadJson = string.IsNullOrWhiteSpace(payloadJson) ? null : payloadJson,
        };
    }

    public void MarkDispatched()
    {
        if (Status != WorkflowTimerStatus.Scheduled)
            throw new InvalidOperationException("Only a scheduled timer can be dispatched.");

        Status = WorkflowTimerStatus.Dispatched;
    }

    public void MarkFired(DateTimeOffset firedAt)
    {
        if (Status != WorkflowTimerStatus.Dispatched)
            throw new InvalidOperationException("Only a dispatched timer can be marked fired.");

        Status = WorkflowTimerStatus.Fired;
        FiredAt = firedAt;
    }

    public void Cancel()
    {
        if (Status is not (WorkflowTimerStatus.Scheduled or WorkflowTimerStatus.Dispatched))
            throw new InvalidOperationException("Only a pending timer can be cancelled.");

        Status = WorkflowTimerStatus.Cancelled;
    }
}
