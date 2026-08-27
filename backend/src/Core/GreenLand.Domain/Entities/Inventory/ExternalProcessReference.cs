using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Inventory;

public enum ExternalProcessStatus
{
    Started = 1,
    Approved = 2,
    Rejected = 3,
    Returned = 4,
    Cancelled = 5,
}

/// <summary>
/// Links an Inventory document to a process running in the shared Workflow/Approval/Task platform
/// (spec §35 ExternalProcessReference) without Inventory owning any workflow internals. Populated
/// when a document crosses an approval boundary and updated when the outcome arrives. The
/// WorkflowInstanceId / WorkflowTaskId let a shared task deep-link back to the Inventory screen
/// (spec §3.3, §4.2).
/// </summary>
public sealed class ExternalProcessReference : AuditableEntity
{
    public string InventoryEntityType { get; private set; } = null!;

    public Guid InventoryEntityId { get; private set; }

    /// <summary>Business process code both sides agree on, e.g. <c>INVENTORY_PURCHASE_REQUISITION_APPROVAL</c> (spec §37.1).</summary>
    public string ProcessCode { get; private set; } = null!;

    public Guid? WorkflowInstanceId { get; private set; }

    public Guid? WorkflowTaskId { get; private set; }

    public ExternalProcessStatus Status { get; private set; }

    /// <summary>The Inventory document row version at the time the process started — detects stale outcomes (spec §4.2, §37.2).</summary>
    public byte[] StartedAtRowVersion { get; private set; } = [];

    public DateTimeOffset LinkedAt { get; private set; }

    public DateTimeOffset? OutcomeAt { get; private set; }

    public string? OutcomeReason { get; private set; }

    private ExternalProcessReference()
    {
    }

    public static ExternalProcessReference Start(
        string inventoryEntityType,
        Guid inventoryEntityId,
        string processCode,
        byte[] startedAtRowVersion,
        DateTimeOffset linkedAt,
        Guid? workflowInstanceId = null)
    {
        if (string.IsNullOrWhiteSpace(inventoryEntityType))
            throw new ArgumentException("Entity type is required.", nameof(inventoryEntityType));

        if (string.IsNullOrWhiteSpace(processCode))
            throw new ArgumentException("Process code is required.", nameof(processCode));

        return new ExternalProcessReference
        {
            InventoryEntityType = inventoryEntityType.Trim(),
            InventoryEntityId = inventoryEntityId,
            ProcessCode = processCode.Trim(),
            WorkflowInstanceId = workflowInstanceId,
            Status = ExternalProcessStatus.Started,
            StartedAtRowVersion = startedAtRowVersion,
            LinkedAt = linkedAt,
        };
    }

    public void RecordOutcome(ExternalProcessStatus status, DateTimeOffset outcomeAt, string? reason, Guid? workflowTaskId = null)
    {
        Status = status;
        OutcomeAt = outcomeAt;
        OutcomeReason = reason;
        if (workflowTaskId is not null)
            WorkflowTaskId = workflowTaskId;
    }

    public void LinkInstance(Guid workflowInstanceId) => WorkflowInstanceId = workflowInstanceId;
}
