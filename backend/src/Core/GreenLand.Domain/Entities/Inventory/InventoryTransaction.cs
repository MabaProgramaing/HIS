using GreenLand.Domain.Common;
using GreenLand.Domain.Events.Inventory;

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

    /// <summary>
    /// The stock status this transaction's quantity affects (spec §9). Defaults to
    /// <see cref="StockStatus.Available"/> so every pre-existing row and every simple receipt/issue
    /// keeps behaving exactly as before. Status-move types come in Out/In pairs targeting two
    /// different statuses.
    /// </summary>
    public StockStatus StockStatus { get; private set; }

    public string? ReferenceNumber { get; private set; }

    public string? ReasonCode { get; private set; }

    /// <summary>
    /// Structured destination for outbound (typically Issue) transactions -- e.g. the department/ward
    /// warehouse stock was issued to. Additive to <see cref="ReferenceNumber"/>, which remains a free-text
    /// fallback/notes field; older rows posted before this field existed keep it null and continue to rely
    /// on ReferenceNumber alone.
    /// </summary>
    public Guid? DestinationWarehouseId { get; private set; }

    public Guid? ReversalOfTransactionId { get; private set; }

    /// <summary>Lot/batch number this transaction's quantity belongs to (denormalized for display/search).</summary>
    public string? LotNumber { get; private set; }

    /// <summary>The <see cref="StockLot"/> this movement's quantity belongs to (spec §35). Nullable for non-lot items and legacy rows.</summary>
    public Guid? StockLotId { get; private set; }

    /// <summary>The <see cref="StockSerial"/> this movement concerns, for serial-controlled items.</summary>
    public Guid? StockSerialId { get; private set; }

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
        DateOnly? expiryDate = null,
        Guid? destinationWarehouseId = null,
        Guid? stockLotId = null,
        Guid? stockSerialId = null,
        StockStatus stockStatus = StockStatus.Available)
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
            StockLotId = stockLotId,
            StockSerialId = stockSerialId,
            StockStatus = stockStatus,
            ExpiryDate = expiryDate,
            DestinationWarehouseId = destinationWarehouseId
        };
    }

    /// <summary>
    /// Deliberate, narrow exception to this entity's append-only immutability: corrects only the free-text
    /// ReferenceNumber/ReasonCode metadata fields (e.g. a typo in a requisition slip number). Quantity,
    /// Type, ItemId, WarehouseId, and every other field that affects stock balance or the ledger's
    /// historical shape remain permanently fixed at creation -- this method cannot touch them. Because
    /// these two fields are pure documentation of "why"/"what paperwork," not "how much moved," correcting
    /// a typo here does not require a reversal-and-repost the way a quantity or type error would.
    /// </summary>
    public void CorrectReference(string? newReferenceNumber, string? newReasonCode)
    {
        ReferenceNumber = string.IsNullOrWhiteSpace(newReferenceNumber) ? null : newReferenceNumber.Trim();
        ReasonCode = string.IsNullOrWhiteSpace(newReasonCode) ? null : newReasonCode.Trim();
    }

    /// <summary>Raises <see cref="StockIssuedDomainEvent"/> for an Issue transaction (spec §36).</summary>
    public void RaiseIssued() =>
        AddDomainEvent(new StockIssuedDomainEvent(Id, ItemId, WarehouseId, Quantity, DestinationWarehouseId));

    /// <summary>
    /// Raises <see cref="StockLowDetectedDomainEvent"/> when a post-movement available balance sits
    /// at/below the item's reorder point (spec §19.1). Notification-worthy — no local notification
    /// engine (spec §37.3).
    /// </summary>
    public void RaiseStockLow(decimal availableQuantity, decimal reorderPoint) =>
        AddDomainEvent(new StockLowDetectedDomainEvent(ItemId, WarehouseId, availableQuantity, reorderPoint));

    /// <summary>
    /// Raises <see cref="QuarantineReleasedDomainEvent"/> on the inbound leg of a release, so the
    /// event describes stock arriving back in Available rather than leaving the hold (spec §21).
    /// </summary>
    public void RaiseQuarantineReleased(Guid releasedByUserId) =>
        AddDomainEvent(new QuarantineReleasedDomainEvent(ItemId, WarehouseId, StockLotId, Quantity, releasedByUserId));

    private static readonly HashSet<InventoryTransactionType> InboundTypes =
    [
        InventoryTransactionType.OpeningBalance, InventoryTransactionType.Receipt,
        InventoryTransactionType.PositiveAdjustment, InventoryTransactionType.TransferIn,
        InventoryTransactionType.StatusChangeIn, InventoryTransactionType.ReservationRelease,
        InventoryTransactionType.QuarantineRelease, InventoryTransactionType.TransferReceiveIn,
        InventoryTransactionType.RecallReleaseIn, InventoryTransactionType.ReturnIn,
    ];

    /// <summary>
    /// True when this type adds quantity to its <see cref="StockStatus"/> bucket; false when it
    /// removes quantity. Used both for per-status balance and (via <see cref="IsStatusMove"/>
    /// filtering) for total on-hand.
    /// </summary>
    public static bool IsInbound(InventoryTransactionType type) => InboundTypes.Contains(type);

    /// <summary>Signed effect on this transaction's status bucket: +Quantity inbound, −Quantity outbound.</summary>
    public decimal SignedQuantity => IsInbound(Type) ? Quantity : -Quantity;

    /// <summary>
    /// True for the same-warehouse status-swap types that move quantity between two statuses
    /// without changing total on-hand (Reservation hold/release, Quarantine in/release, Recall
    /// block/release, generic StatusChange). Excluded when computing total on-hand — they only move
    /// the per-status split. Disposal, return, and transfer legs are NOT status moves: they change
    /// total on-hand and are counted normally.
    /// </summary>
    public static bool IsStatusMove(InventoryTransactionType type) =>
        type is InventoryTransactionType.StatusChangeOut or InventoryTransactionType.StatusChangeIn
            or InventoryTransactionType.ReservationHold or InventoryTransactionType.ReservationRelease
            or InventoryTransactionType.QuarantineIn or InventoryTransactionType.QuarantineRelease
            or InventoryTransactionType.RecallBlockOut or InventoryTransactionType.RecallReleaseIn;
}
