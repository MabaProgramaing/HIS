using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// One running (or completed) execution of a <see cref="WorkflowDefinition"/> against a concrete entity
/// (e.g. one <c>CompensationChangeRequest</c>). <see cref="ContextDataJson"/> is captured once at
/// <see cref="Create"/> time -- the same "snapshot at submission, never re-resolve later" principle this
/// codebase already applies everywhere (e.g. <c>LeaveRequest.TotalDays</c>) -- so a step's condition
/// always evaluates against the facts as they stood when the request was submitted, even if the
/// underlying entity changes later. All step progression is owned by <c>WorkflowRuntimeService</c>; this
/// entity only enforces its own state-transition invariants.
/// </summary>
public sealed class WorkflowInstance : AuditableEntity
{
    public Guid WorkflowDefinitionId { get; private set; }

    public string EntityType { get; private set; } = null!;

    public Guid EntityId { get; private set; }

    public Guid RequesterEmployeeId { get; private set; }

    public WorkflowInstanceStatus Status { get; private set; }

    public Guid? CurrentStepDefinitionId { get; private set; }

    public string ContextDataJson { get; private set; } = "{}";

    public DateTimeOffset StartedAt { get; private set; }

    public DateTimeOffset? CompletedAt { get; private set; }

    public string? RejectionReason { get; private set; }

    private WorkflowInstance()
    {
    }

    public static WorkflowInstance Create(
        Guid workflowDefinitionId, string entityType, Guid entityId, Guid requesterEmployeeId, string contextDataJson, DateTimeOffset startedAt)
    {
        if (workflowDefinitionId == Guid.Empty)
            throw new ArgumentException("Workflow definition is required.", nameof(workflowDefinitionId));

        if (string.IsNullOrWhiteSpace(entityType))
            throw new ArgumentException("Entity type is required.", nameof(entityType));

        if (entityId == Guid.Empty)
            throw new ArgumentException("Entity id is required.", nameof(entityId));

        if (requesterEmployeeId == Guid.Empty)
            throw new ArgumentException("Requester employee is required.", nameof(requesterEmployeeId));

        return new WorkflowInstance
        {
            WorkflowDefinitionId = workflowDefinitionId,
            EntityType = entityType.Trim(),
            EntityId = entityId,
            RequesterEmployeeId = requesterEmployeeId,
            Status = WorkflowInstanceStatus.Running,
            ContextDataJson = string.IsNullOrWhiteSpace(contextDataJson) ? "{}" : contextDataJson,
            StartedAt = startedAt
        };
    }

    public void MoveToStep(Guid stepDefinitionId)
    {
        if (Status != WorkflowInstanceStatus.Running)
            throw new InvalidOperationException("This workflow instance is not running.");

        CurrentStepDefinitionId = stepDefinitionId;
    }

    public void Approve(DateTimeOffset completedAt)
    {
        if (Status != WorkflowInstanceStatus.Running)
            throw new InvalidOperationException("Only a running workflow instance can be approved.");

        Status = WorkflowInstanceStatus.Approved;
        CurrentStepDefinitionId = null;
        CompletedAt = completedAt;
    }

    public void Reject(string? reason, DateTimeOffset completedAt)
    {
        if (Status != WorkflowInstanceStatus.Running)
            throw new InvalidOperationException("Only a running workflow instance can be rejected.");

        Status = WorkflowInstanceStatus.Rejected;
        CurrentStepDefinitionId = null;
        CompletedAt = completedAt;
        RejectionReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
    }

    public void ReturnForModification(string? reason, DateTimeOffset completedAt)
    {
        if (Status != WorkflowInstanceStatus.Running)
            throw new InvalidOperationException("Only a running workflow instance can be returned for modification.");

        Status = WorkflowInstanceStatus.ReturnedForModification;
        CurrentStepDefinitionId = null;
        CompletedAt = completedAt;
        RejectionReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
    }

    /// <summary>Called when the owning entity is cancelled (e.g. <c>CancelCompensationChangeRequestCommand</c>)
    /// while its workflow is still running, so no instance is ever left dangling in <see cref="WorkflowInstanceStatus.Running"/>
    /// with nobody left to decide it.</summary>
    public void Cancel(DateTimeOffset completedAt)
    {
        if (Status != WorkflowInstanceStatus.Running)
            throw new InvalidOperationException("Only a running workflow instance can be cancelled.");

        Status = WorkflowInstanceStatus.Cancelled;
        CurrentStepDefinitionId = null;
        CompletedAt = completedAt;
    }
}
