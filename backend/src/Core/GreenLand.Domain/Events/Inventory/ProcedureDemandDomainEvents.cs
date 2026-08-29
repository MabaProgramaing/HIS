using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events.Inventory;

/// <summary>
/// Raised when a procedure's materials are actually held (spec §10.3). Distinct from the demand
/// calculation: knowing what a case needs commits nothing, whereas reserving it takes the stock out
/// of everyone else's reach.
/// </summary>
public sealed class ProcedureMaterialsReservedDomainEvent(
    Guid procedureTemplateId,
    string procedureCode,
    Guid? procedureReferenceId,
    Guid warehouseId,
    int reservedLineCount,
    decimal totalReservedQuantity) : IDomainEvent
{
    public Guid ProcedureTemplateId { get; } = procedureTemplateId;

    public string ProcedureCode { get; } = procedureCode;

    /// <summary>The scheduled case this stock is held for, when one was named.</summary>
    public Guid? ProcedureReferenceId { get; } = procedureReferenceId;

    public Guid WarehouseId { get; } = warehouseId;

    public int ReservedLineCount { get; } = reservedLineCount;

    public decimal TotalReservedQuantity { get; } = totalReservedQuantity;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
