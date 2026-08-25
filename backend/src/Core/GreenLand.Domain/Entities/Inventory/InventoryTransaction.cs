using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Inventory;

/// <summary>
/// An immutable ledger entry. Once posted, a transaction is never updated or deleted -- corrections
/// happen by posting a reversal transaction that references this one (see <see cref="ReversalOfTransactionId"/>).
/// StockBalance is a read model derived from these entries, never the other way around.
/// </summary>
public sealed class InventoryTransaction : AuditableEntity
{
    public InventoryTransactionType Type { get; private set; }

    public Guid ItemId { get; private set; }

    public Guid WarehouseId { get; private set; }

    public Guid? LocationId { get; private set; }

    /// <summary>Quantity normalized into the item's base UOM. Always positive; direction comes from <see cref="Type"/>.</summary>
    public decimal Quantity { get; private set; }

    public string? ReferenceNumber { get; private set; }

    public string? ReasonCode { get; private set; }

    public Guid? ReversalOfTransactionId { get; private set; }

    /// <summary>Lot/batch number this transaction's quantity belongs to. Captured, not yet used for FEFO picking.</summary>
    public string? LotNumber { get; private set; }

    public DateOnly? ExpiryDate { get; private set; }

    private InventoryTransaction()
    {
    }

    public static InventoryTransaction Create(
        InventoryTransactionType type,
        Guid itemId,
        Guid warehouseId,
        decimal quantity,
        Guid? locationId = null,
        string? referenceNumber = null,
        string? reasonCode = null,
        Guid? reversalOfTransactionId = null,
        string? lotNumber = null,
        DateOnly? expiryDate = null)
    {
        if (itemId == Guid.Empty)
            throw new ArgumentException("Item is required.", nameof(itemId));

        if (warehouseId == Guid.Empty)
            throw new ArgumentException("Warehouse is required.", nameof(warehouseId));

        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity), "Transaction quantity must be positive.");

        return new InventoryTransaction
        {
            Type = type,
            ItemId = itemId,
            WarehouseId = warehouseId,
            LocationId = locationId,
            Quantity = quantity,
            ReferenceNumber = string.IsNullOrWhiteSpace(referenceNumber) ? null : referenceNumber.Trim(),
            ReasonCode = string.IsNullOrWhiteSpace(reasonCode) ? null : reasonCode.Trim(),
            ReversalOfTransactionId = reversalOfTransactionId,
            LotNumber = string.IsNullOrWhiteSpace(lotNumber) ? null : lotNumber.Trim(),
            ExpiryDate = expiryDate
        };
    }

    public static bool IsInbound(InventoryTransactionType type) =>
        type is InventoryTransactionType.OpeningBalance or InventoryTransactionType.Receipt
            or InventoryTransactionType.PositiveAdjustment or InventoryTransactionType.TransferIn;
}
