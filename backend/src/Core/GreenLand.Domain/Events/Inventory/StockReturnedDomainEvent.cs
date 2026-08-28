using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events.Inventory;

/// <summary>
/// Raised when returned stock is posted back to the ledger (spec §20.2, §36). Carries both the
/// disposition and the resulting status, because "it came back" and "it can be used again" are
/// different facts and consumers care about the second one.
/// </summary>
public sealed class StockReturnedDomainEvent(
    Guid returnTransactionId,
    string number,
    string returnType,
    Guid itemId,
    Guid? stockLotId,
    decimal quantity,
    Guid warehouseId,
    string disposition,
    string targetStatus) : IDomainEvent
{
    public Guid ReturnTransactionId { get; } = returnTransactionId;

    public string Number { get; } = number;

    public string ReturnType { get; } = returnType;

    public Guid ItemId { get; } = itemId;

    public Guid? StockLotId { get; } = stockLotId;

    public decimal Quantity { get; } = quantity;

    public Guid WarehouseId { get; } = warehouseId;

    public string Disposition { get; } = disposition;

    /// <summary>The stock status the quantity landed in — Available only when it is genuinely usable.</summary>
    public string TargetStatus { get; } = targetStatus;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
