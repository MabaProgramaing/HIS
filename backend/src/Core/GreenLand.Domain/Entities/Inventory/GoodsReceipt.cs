using GreenLand.Domain.Common;
using GreenLand.Domain.Events.Inventory;

namespace GreenLand.Domain.Entities.Inventory;

/// <summary>
/// Records what was physically received against a PurchaseOrder. Creating a GoodsReceipt does not
/// by itself move inventory -- GoodsReceiptCommandHandler posts one Receipt InventoryTransaction per
/// line after this entity is saved, keeping "what was received" (this) separate from "what happened
/// to stock" (the ledger), matching the spec's inventory-ledger-is-the-source-of-truth rule.
/// </summary>
public sealed class GoodsReceipt : AuditableEntity
{
    public string Number { get; private set; } = null!;

    public Guid PurchaseOrderId { get; private set; }

    public DateTimeOffset ReceivedAt { get; private set; }

    public string? ReferenceNumber { get; private set; }

    public GoodsReceiptStatus Status { get; private set; } = GoodsReceiptStatus.Posted;

    private readonly List<GoodsReceiptLine> _lines = [];

    public IReadOnlyCollection<GoodsReceiptLine> Lines => _lines.AsReadOnly();

    private GoodsReceipt()
    {
    }

    /// <summary>
    /// numberFactory receives the entity's own (already-unique) Id so the document number can be
    /// derived from it, instead of the caller minting a second, separately-random value that risks
    /// colliding with another one created around the same time.
    /// </summary>
    public static GoodsReceipt Create(
        Func<Guid, string> numberFactory, Guid purchaseOrderId, DateTimeOffset receivedAt, string? referenceNumber = null)
    {
        ArgumentNullException.ThrowIfNull(numberFactory);

        if (purchaseOrderId == Guid.Empty)
            throw new ArgumentException("Purchase order is required.", nameof(purchaseOrderId));

        var receipt = new GoodsReceipt
        {
            PurchaseOrderId = purchaseOrderId,
            ReceivedAt = receivedAt,
            ReferenceNumber = string.IsNullOrWhiteSpace(referenceNumber) ? null : referenceNumber.Trim(),
            Status = GoodsReceiptStatus.Posted
        };

        var number = numberFactory(receipt.Id);

        if (string.IsNullOrWhiteSpace(number))
            throw new ArgumentException("Goods receipt number is required.", nameof(numberFactory));

        receipt.Number = number.Trim();

        return receipt;
    }

    public void AddLine(Guid purchaseOrderLineId, Guid itemId, decimal quantity, decimal? bonusQuantity = null, decimal? unitCost = null) =>
        _lines.Add(GoodsReceiptLine.Create(purchaseOrderLineId, itemId, quantity, bonusQuantity, unitCost));

    /// <summary>
    /// Raises the <see cref="GoodsReceivedDomainEvent"/> once the receipt's lines are finalised. The
    /// command handler calls this after adding all lines and before the first SaveChanges so the
    /// event dispatches inside the same transaction as the receipt and its ledger transactions.
    /// </summary>
    public void MarkReceived(Guid warehouseId) =>
        AddDomainEvent(new GoodsReceivedDomainEvent(Id, Number, PurchaseOrderId, warehouseId, _lines.Count));

    /// <summary>
    /// Transitions Posted -&gt; Voided. Voiding never edits or deletes this record or its lines --
    /// the command handler posts a reversing Issue InventoryTransaction per line separately; this
    /// method only flips the header's status so the receipt can no longer be voided a second time.
    /// </summary>
    public void Void()
    {
        if (Status != GoodsReceiptStatus.Posted)
            throw new InvalidOperationException($"Cannot void a goods receipt in {Status} status.");

        Status = GoodsReceiptStatus.Voided;
    }
}
