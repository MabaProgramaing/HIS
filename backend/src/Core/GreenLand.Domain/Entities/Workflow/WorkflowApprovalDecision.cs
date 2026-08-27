using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Workflow;

/// <summary>
/// An immutable, append-only record of one approval decision (spec §16). Never mutated after
/// creation — corrections happen through new workflow activity, not by rewriting decisions.
/// Effective principal equals the actor until delegation lands in a later phase (SWF-DEL-004).
/// </summary>
public sealed class WorkflowApprovalDecision : AuditableEntity
{
    public Guid WorkflowTaskId { get; private set; }

    public Guid WorkflowInstanceId { get; private set; }

    public string StepKey { get; private set; } = null!;

    public Guid ActorId { get; private set; }

    public Guid EffectivePrincipalId { get; private set; }

    public WorkflowDecision Decision { get; private set; }

    public string? Comment { get; private set; }

    public DateTimeOffset DecidedAt { get; private set; }

    private WorkflowApprovalDecision()
    {
    }

    public static WorkflowApprovalDecision Create(
        Guid workflowTaskId,
        Guid workflowInstanceId,
        string stepKey,
        Guid actorId,
        Guid effectivePrincipalId,
        WorkflowDecision decision,
        string? comment,
        DateTimeOffset decidedAt)
    {
        if (workflowTaskId == Guid.Empty)
            throw new ArgumentException("Task id is required.", nameof(workflowTaskId));

        if (workflowInstanceId == Guid.Empty)
            throw new ArgumentException("Workflow instance id is required.", nameof(workflowInstanceId));

        if (string.IsNullOrWhiteSpace(stepKey))
            throw new ArgumentException("Step key is required.", nameof(stepKey));

        if (actorId == Guid.Empty)
            throw new ArgumentException("Actor is required.", nameof(actorId));

        if (effectivePrincipalId == Guid.Empty)
            throw new ArgumentException("Effective principal is required.", nameof(effectivePrincipalId));

        if (decision != WorkflowDecision.Approved && string.IsNullOrWhiteSpace(comment))
            throw new ArgumentException("A comment is mandatory for rejection and return decisions.", nameof(comment));

        return new WorkflowApprovalDecision
        {
            WorkflowTaskId = workflowTaskId,
            WorkflowInstanceId = workflowInstanceId,
            StepKey = stepKey.Trim(),
            ActorId = actorId,
            EffectivePrincipalId = effectivePrincipalId,
            Decision = decision,
            Comment = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim(),
            DecidedAt = decidedAt,
        };
    }
}
