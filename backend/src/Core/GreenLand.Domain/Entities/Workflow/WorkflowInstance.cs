using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Workflow;

/// <summary>
/// A runtime execution of one published workflow definition version for one business request.
/// Pins the exact version it started on (SWF-VER-002) and carries a small, typed orchestration
/// context — never a copy of the source domain record (spec §12). <see cref="ActiveBusinessKey"/>
/// is set while the instance is active and cleared on terminal states; a unique index on it gives
/// duplicate-trigger protection (spec §11) without status-filtered indexes.
/// </summary>
public sealed class WorkflowInstance : AuditableEntity
{
    public Guid WorkflowDefinitionId { get; private set; }

    public Guid WorkflowDefinitionVersionId { get; private set; }

    public string DefinitionCode { get; private set; } = null!;

    public string SourceModule { get; private set; } = null!;

    public string SourceEntityType { get; private set; } = null!;

    public string SourceEntityId { get; private set; } = null!;

    public string BusinessKey { get; private set; } = null!;

    public string? ActiveBusinessKey { get; private set; }

    public WorkflowInstanceStatus Status { get; private set; }

    public string? CurrentStepKey { get; private set; }

    public string ContextJson { get; private set; } = null!;

    public Guid InitiatorId { get; private set; }

    public Guid CorrelationId { get; private set; }

    public DateTimeOffset StartedAt { get; private set; }

    public DateTimeOffset? CompletedAt { get; private set; }

    public string? TerminalReason { get; private set; }

    private WorkflowInstance()
    {
    }

    public static WorkflowInstance Create(
        Guid workflowDefinitionId,
        Guid workflowDefinitionVersionId,
        string definitionCode,
        string sourceModule,
        string sourceEntityType,
        string sourceEntityId,
        string businessKey,
        string contextJson,
        Guid initiatorId,
        DateTimeOffset startedAt)
    {
        if (workflowDefinitionId == Guid.Empty)
            throw new ArgumentException("Workflow definition id is required.", nameof(workflowDefinitionId));

        if (workflowDefinitionVersionId == Guid.Empty)
            throw new ArgumentException("Workflow definition version id is required.", nameof(workflowDefinitionVersionId));

        if (string.IsNullOrWhiteSpace(definitionCode))
            throw new ArgumentException("Definition code is required.", nameof(definitionCode));

        if (string.IsNullOrWhiteSpace(sourceModule))
            throw new ArgumentException("Source module is required.", nameof(sourceModule));

        if (string.IsNullOrWhiteSpace(sourceEntityType))
            throw new ArgumentException("Source entity type is required.", nameof(sourceEntityType));

        if (string.IsNullOrWhiteSpace(sourceEntityId))
            throw new ArgumentException("Source entity id is required.", nameof(sourceEntityId));

        if (string.IsNullOrWhiteSpace(businessKey))
            throw new ArgumentException("Business key is required.", nameof(businessKey));

        if (initiatorId == Guid.Empty)
            throw new ArgumentException("Initiator is required.", nameof(initiatorId));

        var instance = new WorkflowInstance
        {
            WorkflowDefinitionId = workflowDefinitionId,
            WorkflowDefinitionVersionId = workflowDefinitionVersionId,
            DefinitionCode = definitionCode.Trim(),
            SourceModule = sourceModule.Trim(),
            SourceEntityType = sourceEntityType.Trim(),
            SourceEntityId = sourceEntityId.Trim(),
            BusinessKey = businessKey.Trim(),
            Status = WorkflowInstanceStatus.Running,
            ContextJson = string.IsNullOrWhiteSpace(contextJson) ? "{}" : contextJson,
            InitiatorId = initiatorId,
            CorrelationId = Guid.CreateVersion7(),
            StartedAt = startedAt,
        };

        instance.ActiveBusinessKey = BuildActiveBusinessKey(
            instance.DefinitionCode, instance.SourceModule, instance.SourceEntityId, instance.BusinessKey);

        return instance;
    }

    public static string BuildActiveBusinessKey(
        string definitionCode, string sourceModule, string sourceEntityId, string businessKey) =>
        $"{definitionCode}|{sourceModule}|{sourceEntityId}|{businessKey}";

    public void MoveToStep(string stepKey)
    {
        EnsureActive();
        CurrentStepKey = stepKey;
        Status = WorkflowInstanceStatus.Running;
    }

    public void MarkWaiting()
    {
        EnsureActive();
        Status = WorkflowInstanceStatus.Waiting;
    }

    public void UpdateContext(string contextJson)
    {
        EnsureActive();

        if (string.IsNullOrWhiteSpace(contextJson))
            throw new ArgumentException("Context JSON is required.", nameof(contextJson));

        ContextJson = contextJson;
    }

    public void Complete(DateTimeOffset completedAt) =>
        Terminate(WorkflowInstanceStatus.Completed, completedAt, null);

    public void RejectTerminal(DateTimeOffset completedAt, string? reason) =>
        Terminate(WorkflowInstanceStatus.Rejected, completedAt, reason);

    public void Cancel(DateTimeOffset completedAt, string? reason) =>
        Terminate(WorkflowInstanceStatus.Cancelled, completedAt, reason);

    public void Fail(DateTimeOffset completedAt, string reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("Failure reason is required.", nameof(reason));

        Terminate(WorkflowInstanceStatus.Failed, completedAt, reason);
    }

    public bool IsActive => Status is WorkflowInstanceStatus.Running or WorkflowInstanceStatus.Waiting;

    private void Terminate(WorkflowInstanceStatus terminalStatus, DateTimeOffset completedAt, string? reason)
    {
        EnsureActive();
        Status = terminalStatus;
        CompletedAt = completedAt;
        TerminalReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        CurrentStepKey = null;
        ActiveBusinessKey = null;

        // The platform's outcome facts (spec §39): source modules subscribe to apply their own
        // authoritative final transition — the engine never mutates module data itself.
        if (terminalStatus == WorkflowInstanceStatus.Completed)
            AddDomainEvent(new Events.WorkflowInstanceCompletedDomainEvent(
                Id, DefinitionCode, SourceModule, SourceEntityType, SourceEntityId));
        else if (terminalStatus == WorkflowInstanceStatus.Rejected)
            AddDomainEvent(new Events.WorkflowInstanceRejectedDomainEvent(
                Id, DefinitionCode, SourceModule, SourceEntityType, SourceEntityId, TerminalReason));
    }

    private void EnsureActive()
    {
        if (!IsActive)
            throw new InvalidOperationException("This workflow instance has already reached a terminal state.");
    }
}
