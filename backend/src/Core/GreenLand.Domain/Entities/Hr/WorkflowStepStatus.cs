namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// A hard <see cref="WorkflowStepDecisionType.Rejected"/> decision and a
/// <see cref="WorkflowStepDecisionType.ReturnedForModification"/> one both land a step here as
/// <see cref="Rejected"/> -- this enum has no separate "returned" value, since the distinction between
/// the two lives on the <see cref="WorkflowInstance.Status"/> the step's outcome drove and on the actual
/// <see cref="WorkflowStepDecision.Decision"/> row, which is the real source of truth for what happened.
/// </summary>
public enum WorkflowStepStatus
{
    Pending = 1,
    Approved = 2,
    Rejected = 3,
    Skipped = 4,
    Escalated = 5
}
