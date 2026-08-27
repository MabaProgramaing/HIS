namespace GreenLand.Domain.Entities.Workflow;

/// <summary>
/// Append-only workflow process trail (spec §51): every start, step activation, approver
/// resolution, task creation, decision, and terminal outcome. Like AuditLog, deliberately not an
/// AuditableEntity — an audit record is never updated or soft-deleted, and it is written inside the
/// same transaction as the runtime change it describes so the trail exists iff the change committed.
/// </summary>
public sealed class WorkflowAuditEvent
{
    public Guid Id { get; private init; } = Guid.CreateVersion7();

    public Guid WorkflowInstanceId { get; private init; }

    public string EventType { get; private init; } = null!;

    public string? StepKey { get; private init; }

    public Guid? TaskId { get; private init; }

    public Guid? ActorId { get; private init; }

    public string? Details { get; private init; }

    public Guid CorrelationId { get; private init; }

    public DateTimeOffset OccurredAt { get; private init; }

    private WorkflowAuditEvent()
    {
    }

    public static WorkflowAuditEvent Create(
        Guid workflowInstanceId,
        string eventType,
        Guid correlationId,
        DateTimeOffset occurredAt,
        string? stepKey = null,
        Guid? taskId = null,
        Guid? actorId = null,
        string? details = null)
    {
        if (workflowInstanceId == Guid.Empty)
            throw new ArgumentException("Workflow instance id is required.", nameof(workflowInstanceId));

        if (string.IsNullOrWhiteSpace(eventType))
            throw new ArgumentException("Event type is required.", nameof(eventType));

        return new WorkflowAuditEvent
        {
            WorkflowInstanceId = workflowInstanceId,
            EventType = eventType,
            CorrelationId = correlationId,
            OccurredAt = occurredAt,
            StepKey = stepKey,
            TaskId = taskId,
            ActorId = actorId,
            Details = string.IsNullOrWhiteSpace(details) ? null : details,
        };
    }
}
