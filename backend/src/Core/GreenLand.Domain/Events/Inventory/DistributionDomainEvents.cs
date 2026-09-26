using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events.Inventory;

/// <summary>Raised when a department submits a request for stock (spec §14.2, §36).</summary>
public sealed class DepartmentRequisitionSubmittedDomainEvent(
    Guid departmentRequisitionId,
    string number,
    Guid requestingWarehouseId,
    Guid supplyingWarehouseId,
    string priority,
    decimal totalRequestedQuantity) : IDomainEvent
{
    public Guid DepartmentRequisitionId { get; } = departmentRequisitionId;

    public string Number { get; } = number;

    public Guid RequestingWarehouseId { get; } = requestingWarehouseId;

    public Guid SupplyingWarehouseId { get; } = supplyingWarehouseId;

    public string Priority { get; } = priority;

    public decimal TotalRequestedQuantity { get; } = totalRequestedQuantity;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}

/// <summary>
/// Raised when stock leaves the supplying store for a department (spec §14.2). Carries the backorder
/// flag because an issue that did not fully satisfy the request is what procurement needs to see.
/// </summary>
public sealed class StockIssuedToDepartmentDomainEvent(
    Guid departmentRequisitionId,
    string number,
    Guid supplyingWarehouseId,
    Guid requestingWarehouseId,
    decimal issuedQuantity,
    bool hasBackorder) : IDomainEvent
{
    public Guid DepartmentRequisitionId { get; } = departmentRequisitionId;

    public string Number { get; } = number;

    public Guid SupplyingWarehouseId { get; } = supplyingWarehouseId;

    public Guid RequestingWarehouseId { get; } = requestingWarehouseId;

    public decimal IssuedQuantity { get; } = issuedQuantity;

    public bool HasBackorder { get; } = hasBackorder;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}

/// <summary>
/// Raised when a transfer's received quantity disagrees with what was dispatched (spec §15.3). Stock
/// that left one store and did not arrive at another is a loss until someone accounts for it, so this
/// is deliberately its own event rather than a field on a completion notice.
/// </summary>
public sealed class TransferDiscrepancyDetectedDomainEvent(
    Guid stockTransferId,
    string number,
    Guid sourceWarehouseId,
    Guid destinationWarehouseId,
    decimal dispatchedQuantity,
    decimal receivedQuantity) : IDomainEvent
{
    public Guid StockTransferId { get; } = stockTransferId;

    public string Number { get; } = number;

    public Guid SourceWarehouseId { get; } = sourceWarehouseId;

    public Guid DestinationWarehouseId { get; } = destinationWarehouseId;

    public decimal DispatchedQuantity { get; } = dispatchedQuantity;

    public decimal ReceivedQuantity { get; } = receivedQuantity;

    public decimal VarianceQuantity { get; } = dispatchedQuantity - receivedQuantity;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
