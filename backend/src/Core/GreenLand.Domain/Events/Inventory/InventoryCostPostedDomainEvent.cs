using GreenLand.Domain.Common;
using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Domain.Events.Inventory;

/// <summary>
/// A movement was valued and the item's cost state changed (spec §36, Finance Integration). Carries
/// both the cost of this movement and the resulting average, because a finance consumer needs the
/// first to post the entry and the second to reconcile the stock account.
/// </summary>
public sealed class InventoryCostPostedDomainEvent(
    Guid itemId,
    Guid warehouseId,
    decimal quantity,
    decimal unitCost,
    decimal resultingAverageUnitCost,
    string currencyCode,
    InventoryCostDirection direction,
    InventoryTransactionType? transactionType = null,
    string? reasonCode = null)
    : IDomainEvent
{
    public Guid ItemId { get; } = itemId;

    public Guid WarehouseId { get; } = warehouseId;

    public decimal Quantity { get; } = quantity;

    /// <summary>
    /// Which way the value moved. Quantity is always positive, so without this a consumer cannot tell
    /// a receipt from an issue — which is to say, cannot tell a debit from a credit.
    /// </summary>
    public InventoryCostDirection Direction { get; } = direction;

    /// <summary>What this movement was worth per base unit.</summary>
    public decimal UnitCost { get; } = unitCost;

    /// <summary>The running average left behind after this movement.</summary>
    public decimal ResultingAverageUnitCost { get; } = resultingAverageUnitCost;

    public string CurrencyCode { get; } = currencyCode;

    /// <summary>
    /// The ledger row type that moved the value. Direction alone cannot say whether an outbound
    /// movement was consumption, a write-off, a count loss or one leg of an internal transfer, and
    /// finance books each of those differently. Null on events raised before this was carried.
    /// </summary>
    public InventoryTransactionType? TransactionType { get; } = transactionType;

    /// <summary>The ledger row's reason code, where one was given (e.g. a receipt void).</summary>
    public string? ReasonCode { get; } = reasonCode;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
