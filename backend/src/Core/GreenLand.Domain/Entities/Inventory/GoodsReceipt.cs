using GreenLand.Domain.Common;
using GreenLand.Domain.Events.Inventory;

namespace GreenLand.Domain.Entities.Inventory;

/// <summary>
/// Records what was physically received against a PurchaseOrder. Creating a GoodsReceipt does not
/// by itself move inventory -- GoodsReceiptCommandHandler posts one Receipt InventoryTransaction per
/// line after this entity is saved, keeping "what was received" (this) separate from "what happened
/// to stock" (the ledger), matching the spec's inventory-ledger-is-the-source-of-truth rule.
///
/// Under the received-not-available rule (spec §6.7/§34) those ledger entries post into
/// <see cref="StockStatus.PendingInspection"/> rather than Available: goods that have arrived are
/// on hand but not yet usable, and only a quality inspection (P55) releases them.
/// </summary>
public sealed class GoodsReceipt : AuditableEntity
{
    public string Number { get; private set; } = null!;

    public Guid PurchaseOrderId { get; private set; }

    public DateTimeOffset ReceivedAt { get; private set; }

    public string? ReferenceNumber { get; private set; }

    public GoodsReceiptStatus Status { get; private set; } = GoodsReceiptStatus.PendingInspection;

    /// <summary>Supplier's delivery-note number as printed on the paperwork that came with the shipment.</summary>
    public string? DeliveryNoteNumber { get; private set; }

    /// <summary>Supplier's invoice reference, when the invoice travels with the goods (feeds the 3-way match in P56).</summary>
    public string? InvoiceReference { get; private set; }

    /// <summary>
    /// The advance shipping notice this receipt was raised from, when there was one. Optional: a
    /// delivery that turns up unannounced is received straight against the order, as it always was.
    /// </summary>
    public Guid? AdvanceShippingNoticeId { get; private set; }

    /// <summary>Warehouse the shipment was received into. Denormalized from the PO so the receipt stands alone.</summary>
    public Guid WarehouseId { get; private set; }

    /// <summary>Dock/bay the shipment was received at, when the warehouse models receiving locations.</summary>
    public Guid? ReceivingLocationId { get; private set; }

    /// <summary>The person who physically took delivery — accountability for the count (spec §6.7).</summary>
    public Guid? ReceivedByUserId { get; private set; }

    public PackageCondition PackageCondition { get; private set; } = PackageCondition.Intact;

    public string? PackageConditionNote { get; private set; }

    /// <summary>Temperature reading taken at the dock for a cold-chain shipment, in Celsius (spec §6.7).</summary>
    public decimal? RecordedTemperatureCelsius { get; private set; }

    /// <summary>True when the cold-chain shipment arrived with an intact, in-range temperature record.</summary>
    public bool? ColdChainIntact { get; private set; }

    public string? Notes { get; private set; }

    private readonly List<GoodsReceiptLine> _lines = [];

    public IReadOnlyCollection<GoodsReceiptLine> Lines => _lines.AsReadOnly();

    private readonly List<ReceiptDiscrepancy> _discrepancies = [];

    public IReadOnlyCollection<ReceiptDiscrepancy> Discrepancies => _discrepancies.AsReadOnly();

    private GoodsReceipt()
    {
    }

    /// <summary>
    /// numberFactory receives the entity's own (already-unique) Id so the document number can be
    /// derived from it, instead of the caller minting a second, separately-random value that risks
    /// colliding with another one created around the same time.
    /// </summary>
    public static GoodsReceipt Create(
        Func<Guid, string> numberFactory,
        Guid purchaseOrderId,
        Guid warehouseId,
        DateTimeOffset receivedAt,
        string? referenceNumber = null,
        string? deliveryNoteNumber = null,
        string? invoiceReference = null,
        Guid? receivingLocationId = null,
        Guid? receivedByUserId = null,
        PackageCondition packageCondition = PackageCondition.Intact,
        string? packageConditionNote = null,
        decimal? recordedTemperatureCelsius = null,
        bool? coldChainIntact = null,
        string? notes = null)
    {
        ArgumentNullException.ThrowIfNull(numberFactory);

        if (purchaseOrderId == Guid.Empty)
            throw new ArgumentException("Purchase order is required.", nameof(purchaseOrderId));

        if (warehouseId == Guid.Empty)
            throw new ArgumentException("Warehouse is required.", nameof(warehouseId));

        var receipt = new GoodsReceipt
        {
            PurchaseOrderId = purchaseOrderId,
            WarehouseId = warehouseId,
            ReceivedAt = receivedAt,
            ReferenceNumber = Clean(referenceNumber),
            DeliveryNoteNumber = Clean(deliveryNoteNumber),
            InvoiceReference = Clean(invoiceReference),
            ReceivingLocationId = receivingLocationId,
            ReceivedByUserId = receivedByUserId,
            PackageCondition = packageCondition,
            PackageConditionNote = Clean(packageConditionNote),
            RecordedTemperatureCelsius = recordedTemperatureCelsius,
            ColdChainIntact = coldChainIntact,
            Notes = Clean(notes),
            Status = GoodsReceiptStatus.PendingInspection,
        };

        var number = numberFactory(receipt.Id);

        if (string.IsNullOrWhiteSpace(number))
            throw new ArgumentException("Goods receipt number is required.", nameof(numberFactory));

        receipt.Number = number.Trim();

        return receipt;
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    /// <summary>
    /// Adds one received batch. Called once per lot, so the same purchase-order line can appear on
    /// several rows when a delivery arrives split across batches (spec §6.7).
    /// </summary>
    public GoodsReceiptLine AddLine(
        Guid purchaseOrderLineId,
        Guid itemId,
        decimal quantity,
        decimal? bonusQuantity = null,
        decimal? unitCost = null,
        string? lotNumber = null,
        DateOnly? expiryDate = null,
        DateOnly? manufacturingDate = null,
        Guid? manufacturerId = null,
        string? countryOfOrigin = null,
        Guid? locationId = null,
        StockStatus receivedIntoStatus = StockStatus.PendingInspection)
    {
        var line = GoodsReceiptLine.Create(
            purchaseOrderLineId, itemId, quantity, bonusQuantity, unitCost, lotNumber, expiryDate,
            manufacturingDate, manufacturerId, countryOfOrigin, locationId, receivedIntoStatus);

        _lines.Add(line);

        return line;
    }

    /// <summary>
    /// Records a receiving discrepancy and raises <see cref="ReceiptDiscrepancyDetectedDomainEvent"/>
    /// so procurement picks it up. Recorded against a line when the problem is with one batch, or
    /// against the receipt as a whole for a delivery-level issue such as missing paperwork.
    /// </summary>
    public ReceiptDiscrepancy AddDiscrepancy(
        Guid? goodsReceiptLineId,
        ReceiptDiscrepancyType type,
        string description,
        decimal? expectedQuantity = null,
        decimal? actualQuantity = null,
        decimal? damagedQuantity = null,
        decimal? recordedTemperatureCelsius = null)
    {
        if (goodsReceiptLineId is { } lineId && _lines.All(l => l.Id != lineId))
            throw new ArgumentException("The discrepancy references a line that is not on this receipt.", nameof(goodsReceiptLineId));

        var discrepancy = ReceiptDiscrepancy.Create(
            goodsReceiptLineId, type, description, expectedQuantity, actualQuantity, damagedQuantity, recordedTemperatureCelsius);

        _discrepancies.Add(discrepancy);

        AddDomainEvent(new ReceiptDiscrepancyDetectedDomainEvent(Id, Number, PurchaseOrderId, type, discrepancy.Description));

        return discrepancy;
    }

    /// <summary>Total quantity received across every batch on this receipt.</summary>
    public decimal TotalReceivedQuantity => _lines.Sum(l => l.Quantity);

    public bool HasOpenDiscrepancies =>
        _discrepancies.Any(d => d.Resolution == ReceiptDiscrepancyResolution.Pending);

    /// <summary>
    /// Raises the <see cref="GoodsReceivedDomainEvent"/> once the receipt's lines are finalised, plus
    /// <see cref="PartialReceiptRecordedDomainEvent"/> when the order still has quantity outstanding.
    /// The command handler calls this after adding all lines and before the first SaveChanges so the
    /// events dispatch inside the same transaction as the receipt and its ledger transactions.
    /// </summary>
    public void MarkReceived(Guid warehouseId, decimal orderOpenQuantity)
    {
        AddDomainEvent(new GoodsReceivedDomainEvent(Id, Number, PurchaseOrderId, warehouseId, _lines.Count));

        if (orderOpenQuantity > 0)
            AddDomainEvent(new PartialReceiptRecordedDomainEvent(Id, Number, PurchaseOrderId, orderOpenQuantity));
    }

    /// <summary>Records which announced shipment this receipt is for. Set once, at creation from the ASN.</summary>
    public void LinkAdvanceShippingNotice(Guid advanceShippingNoticeId)
    {
        if (advanceShippingNoticeId == Guid.Empty)
            throw new ArgumentException("Advance shipping notice is required.", nameof(advanceShippingNoticeId));

        if (AdvanceShippingNoticeId is not null)
            throw new InvalidOperationException("This receipt is already linked to a shipping notice.");

        AdvanceShippingNoticeId = advanceShippingNoticeId;
    }

    /// <summary>
    /// Records the outcome of quality inspection (P55). Partial inspection is normal — a receipt with
    /// several batches may be cleared one batch at a time — so the caller states whether every line
    /// has now been inspected rather than this entity guessing.
    /// </summary>
    public void RecordInspection(bool allLinesInspected)
    {
        if (Status is GoodsReceiptStatus.Voided)
            throw new InvalidOperationException("Cannot inspect a voided goods receipt.");

        if (Status is GoodsReceiptStatus.Inspected)
            throw new InvalidOperationException("This goods receipt has already been fully inspected.");

        Status = allLinesInspected ? GoodsReceiptStatus.Inspected : GoodsReceiptStatus.PartiallyInspected;
    }

    /// <summary>
    /// Transitions to Voided. Voiding never edits or deletes this record or its lines -- the command
    /// handler posts the reversing ledger legs separately; this method only flips the header's status
    /// so the receipt can no longer be voided a second time.
    ///
    /// An inspected receipt may be voided too. It used to be refused outright on the grounds that
    /// its stock was "in circulation" -- but whether it is in circulation is a fact about the ledger,
    /// not about the status: a receipt inspected an hour ago with every unit still on the shelf is
    /// as cleanly reversible as one awaiting inspection. So the guard that matters -- every unit the
    /// inspection released must still be on hand in the status it went into -- lives in the handler
    /// where the balances are, and what this refuses is only the receipt that is already void.
    /// </summary>
    public void Void()
    {
        if (Status is GoodsReceiptStatus.Voided)
            throw new InvalidOperationException($"Cannot void a goods receipt in {Status} status.");

        Status = GoodsReceiptStatus.Voided;
    }
}
