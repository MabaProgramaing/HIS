using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events.Inventory;

/// <summary>
/// Raised when a purchase requisition is submitted (spec §6.1, §6.2). The approval-start seam
/// (PurchaseRequisitionWorkflow) reacts to this — routing over total amount / department / facility /
/// controlled-item / urgency / budget-ref facts — and Inventory records the outcome idempotently.
/// With no published definition the requisition simply waits for inline approval by a privileged user.
/// </summary>
public sealed class PurchaseRequisitionSubmittedDomainEvent(
    Guid purchaseRequisitionId,
    string number,
    Guid facilityId,
    Guid departmentWarehouseId,
    decimal estimatedTotal,
    bool hasControlledItem,
    string priority)
    : IDomainEvent
{
    public Guid PurchaseRequisitionId { get; } = purchaseRequisitionId;

    public string Number { get; } = number;

    public Guid FacilityId { get; } = facilityId;

    public Guid DepartmentWarehouseId { get; } = departmentWarehouseId;

    public decimal EstimatedTotal { get; } = estimatedTotal;

    public bool HasControlledItem { get; } = hasControlledItem;

    public string Priority { get; } = priority;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
