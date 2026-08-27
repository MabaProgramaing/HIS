using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Workflow;

/// <summary>
/// One entered step of a workflow instance (spec §59). Records when the step was active and how it
/// ended; routing/resolution explanations go to the append-only workflow audit trail.
/// </summary>
public sealed class WorkflowStepInstance : AuditableEntity
{
    public Guid WorkflowInstanceId { get; private set; }

    public string StepKey { get; private set; } = null!;

    public WorkflowStepType StepType { get; private set; }

    public WorkflowStepStatus Status { get; private set; }

    public DateTimeOffset EnteredAt { get; private set; }

    public DateTimeOffset? ExitedAt { get; private set; }

    public string? Notes { get; private set; }

    private WorkflowStepInstance()
    {
    }

    public static WorkflowStepInstance Create(
        Guid workflowInstanceId,
        string stepKey,
        WorkflowStepType stepType,
        DateTimeOffset enteredAt)
    {
        if (workflowInstanceId == Guid.Empty)
            throw new ArgumentException("Workflow instance id is required.", nameof(workflowInstanceId));

        if (string.IsNullOrWhiteSpace(stepKey))
            throw new ArgumentException("Step key is required.", nameof(stepKey));

        return new WorkflowStepInstance
        {
            WorkflowInstanceId = workflowInstanceId,
            StepKey = stepKey.Trim(),
            StepType = stepType,
            Status = WorkflowStepStatus.Active,
            EnteredAt = enteredAt,
        };
    }

    public void Complete(DateTimeOffset exitedAt, string? notes = null) =>
        Exit(WorkflowStepStatus.Completed, exitedAt, notes);

    public void Cancel(DateTimeOffset exitedAt, string? notes = null) =>
        Exit(WorkflowStepStatus.Cancelled, exitedAt, notes);

    public void Fail(DateTimeOffset exitedAt, string notes)
    {
        if (string.IsNullOrWhiteSpace(notes))
            throw new ArgumentException("Failure notes are required.", nameof(notes));

        Exit(WorkflowStepStatus.Failed, exitedAt, notes);
    }

    private void Exit(WorkflowStepStatus terminalStatus, DateTimeOffset exitedAt, string? notes)
    {
        if (Status != WorkflowStepStatus.Active)
            throw new InvalidOperationException("Only an active step can be exited.");

        Status = terminalStatus;
        ExitedAt = exitedAt;
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
    }
}
