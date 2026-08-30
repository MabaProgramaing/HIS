using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events.Inventory;

/// <summary>
/// Raised when stock is recorded as used on a patient (spec §12.2, §36). Costing and billing consume
/// this; the payload carries identifiers only, never clinical content (spec §41).
/// </summary>
public sealed class PatientItemConsumedDomainEvent(
    Guid patientConsumptionId,
    Guid itemId,
    Guid? stockLotId,
    decimal quantity,
    Guid sourceWarehouseId,
    Guid? patientId,
    Guid? procedureId,
    string source) : IDomainEvent
{
    public Guid PatientConsumptionId { get; } = patientConsumptionId;

    public Guid ItemId { get; } = itemId;

    public Guid? StockLotId { get; } = stockLotId;

    public decimal Quantity { get; } = quantity;

    public Guid SourceWarehouseId { get; } = sourceWarehouseId;

    public Guid? PatientId { get; } = patientId;

    public Guid? ProcedureId { get; } = procedureId;

    /// <summary>Which clinical system reported it, so a consumer can tell an EMR entry from a pharmacy dispense.</summary>
    public string Source { get; } = source;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}

/// <summary>
/// Raised when a consumption is undone (spec §12.2). <see cref="ReturnedToStock"/> is the load-bearing
/// field: billing reverses either way, but stock only comes back when the item was actually returnable.
/// </summary>
public sealed class PatientItemConsumptionReversedDomainEvent(
    Guid patientConsumptionId,
    Guid itemId,
    Guid? stockLotId,
    decimal quantity,
    Guid sourceWarehouseId,
    Guid? patientId,
    bool returnedToStock,
    string reason) : IDomainEvent
{
    public Guid PatientConsumptionId { get; } = patientConsumptionId;

    public Guid ItemId { get; } = itemId;

    public Guid? StockLotId { get; } = stockLotId;

    public decimal Quantity { get; } = quantity;

    public Guid SourceWarehouseId { get; } = sourceWarehouseId;

    public Guid? PatientId { get; } = patientId;

    public bool ReturnedToStock { get; } = returnedToStock;

    public string Reason { get; } = reason;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}

/// <summary>
/// Raised when material issued for a case comes back unused (spec §12.2). Distinct from a plain
/// reversal: this is stock physically returning to the shelf, which is what replenishment and
/// costing need to know about.
/// </summary>
public sealed class UnusedItemReturnedDomainEvent(
    Guid patientConsumptionId,
    Guid itemId,
    Guid? stockLotId,
    decimal quantity,
    Guid warehouseId,
    Guid? patientId,
    Guid? procedureId) : IDomainEvent
{
    public Guid PatientConsumptionId { get; } = patientConsumptionId;

    public Guid ItemId { get; } = itemId;

    public Guid? StockLotId { get; } = stockLotId;

    public decimal Quantity { get; } = quantity;

    public Guid WarehouseId { get; } = warehouseId;

    public Guid? PatientId { get; } = patientId;

    public Guid? ProcedureId { get; } = procedureId;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
