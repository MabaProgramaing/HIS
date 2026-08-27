using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Workflow;

/// <summary>
/// A work item requiring one person's action (approval decision or generic human task, spec §15).
/// Denormalizes the source reference so the unified inbox can list and filter without joining every
/// module. Completion is guarded by status so a stale browser cannot act on a task that was already
/// completed or cancelled (SWF-TASK-003); the optimistic RowVersion token covers the write race.
/// </summary>
public sealed class WorkflowTask : AuditableEntity
{
    public Guid WorkflowInstanceId { get; private set; }

    public Guid StepInstanceId { get; private set; }

    public string StepKey { get; private set; } = null!;

    public WorkflowTaskType TaskType { get; private set; }

    public string Title { get; private set; } = null!;

    public string SourceModule { get; private set; } = null!;

    public string SourceEntityType { get; private set; } = null!;

    public string SourceEntityId { get; private set; } = null!;

    public Guid AssigneeId { get; private set; }

    /// <summary>When set, the assignee acts under this principal's delegated authority (SWF-DEL-004).</summary>
    public Guid? OnBehalfOfId { get; private set; }

    public WorkflowTaskStatus Status { get; private set; }

    public WorkflowTaskPriority Priority { get; private set; }

    public DateTimeOffset? DueAt { get; private set; }

    public DateTimeOffset? ClaimedAt { get; private set; }

    public DateTimeOffset? CompletedAt { get; private set; }

    public Guid? CompletedBy { get; private set; }

    public WorkflowDecision? Decision { get; private set; }

    public string? CompletionComment { get; private set; }

    public string? DeepLink { get; private set; }

    private WorkflowTask()
    {
    }

    public static WorkflowTask Create(
        Guid workflowInstanceId,
        Guid stepInstanceId,
        string stepKey,
        WorkflowTaskType taskType,
        string title,
        string sourceModule,
        string sourceEntityType,
        string sourceEntityId,
        Guid assigneeId,
        WorkflowTaskPriority priority,
        DateTimeOffset? dueAt,
        string? deepLink,
        Guid? onBehalfOfId = null)
    {
        if (workflowInstanceId == Guid.Empty)
            throw new ArgumentException("Workflow instance id is required.", nameof(workflowInstanceId));

        if (stepInstanceId == Guid.Empty)
            throw new ArgumentException("Step instance id is required.", nameof(stepInstanceId));

        if (string.IsNullOrWhiteSpace(stepKey))
            throw new ArgumentException("Step key is required.", nameof(stepKey));

        if (string.IsNullOrWhiteSpace(title))
            throw new ArgumentException("Title is required.", nameof(title));

        if (assigneeId == Guid.Empty)
            throw new ArgumentException("Assignee is required.", nameof(assigneeId));

        return new WorkflowTask
        {
            WorkflowInstanceId = workflowInstanceId,
            StepInstanceId = stepInstanceId,
            StepKey = stepKey.Trim(),
            TaskType = taskType,
            Title = title.Trim(),
            SourceModule = sourceModule.Trim(),
            SourceEntityType = sourceEntityType.Trim(),
            SourceEntityId = sourceEntityId.Trim(),
            AssigneeId = assigneeId,
            OnBehalfOfId = onBehalfOfId == assigneeId ? null : onBehalfOfId,
            Status = WorkflowTaskStatus.Assigned,
            Priority = priority,
            DueAt = dueAt,
            DeepLink = string.IsNullOrWhiteSpace(deepLink) ? null : deepLink.Trim(),
        };
    }

    public bool IsActionable => Status is WorkflowTaskStatus.Assigned or WorkflowTaskStatus.Claimed;

    public void Claim(Guid actorId, DateTimeOffset claimedAt)
    {
        if (Status != WorkflowTaskStatus.Assigned)
            throw new InvalidOperationException("Only an assigned task can be claimed.");

        if (actorId != AssigneeId)
            throw new InvalidOperationException("Only the assignee can claim this task.");

        Status = WorkflowTaskStatus.Claimed;
        ClaimedAt = claimedAt;
    }

    public void Complete(Guid actorId, WorkflowDecision? decision, string? comment, DateTimeOffset completedAt)
    {
        if (!IsActionable)
            throw new InvalidOperationException("This task has already been completed or closed.");

        if (actorId == Guid.Empty)
            throw new ArgumentException("Actor is required.", nameof(actorId));

        if (TaskType == WorkflowTaskType.Approval && decision is null)
            throw new InvalidOperationException("An approval task requires a decision.");

        Status = WorkflowTaskStatus.Completed;
        CompletedAt = completedAt;
        CompletedBy = actorId;
        Decision = decision;
        CompletionComment = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim();
    }

    public void Cancel(DateTimeOffset cancelledAt)
    {
        if (!IsActionable)
            throw new InvalidOperationException("This task has already been completed or closed.");

        Status = WorkflowTaskStatus.Cancelled;
        CompletedAt = cancelledAt;
    }

    public void Reassign(Guid newAssigneeId)
    {
        if (!IsActionable)
            throw new InvalidOperationException("This task has already been completed or closed.");

        if (newAssigneeId == Guid.Empty)
            throw new ArgumentException("New assignee is required.", nameof(newAssigneeId));

        AssigneeId = newAssigneeId;
        Status = WorkflowTaskStatus.Assigned;
        ClaimedAt = null;
    }
}
