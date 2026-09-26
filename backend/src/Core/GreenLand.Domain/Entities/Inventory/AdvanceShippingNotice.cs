using GreenLand.Domain.Common;
using GreenLand.Domain.Events.Inventory;

namespace GreenLand.Domain.Entities.Inventory;

/// <summary>
/// Lifecycle of an advance shipping notice (spec §6.6).
///
/// <see cref="Draft"/> is being assembled; <see cref="Announced"/> is the supplier's committed
/// statement of what is coming and is what receiving works from; <see cref="Received"/> means a
/// goods receipt was raised against it; <see cref="Cancelled"/> means it never arrived and never
/// will. An announced notice does not reserve or commit anything on the purchase order — it is a
/// forecast of a delivery, not the delivery.
/// </summary>
public enum AdvanceShippingNoticeStatus
{
    Draft = 1,
    Announced = 2,
    Received = 3,
    Cancelled = 4,
}

/// <summary>
/// A supplier's notice of a shipment against a purchase order, recorded before it arrives (spec
/// §6.6, §26).
///
/// Without it the receiving dock starts from the purchase order — which says what was ordered
/// months ago, not what is on the truck today. An ASN says what is actually coming, in which
/// quantities, and on which pallet (the SSCC on each line is what the dock scans off the shrink
/// wrap), so a goods receipt raised from it starts with the right lines and the right batches and
/// the receiver corrects the exceptions rather than re-keying the whole delivery.
///
/// It is deliberately <b>not</b> a stock movement and touches no balances. Stock enters on the goods
/// receipt, under the received-not-available rule, exactly as it does without an ASN.
/// </summary>
public sealed class AdvanceShippingNotice : AuditableEntity
{
    public string Number { get; private set; } = null!;

    public Guid PurchaseOrderId { get; private set; }

    public Guid SupplierId { get; private set; }

    /// <summary>The purchase order's warehouse — where the shipment is bound for.</summary>
    public Guid WarehouseId { get; private set; }

    /// <summary>The warehouse's facility, captured so the number is drawn from that facility's sequence.</summary>
    public Guid? FacilityId { get; private set; }

    public AdvanceShippingNoticeStatus Status { get; private set; } = AdvanceShippingNoticeStatus.Draft;

    public DateOnly ExpectedArrivalDate { get; private set; }

    /// <summary>The carrier's own reference (tracking number, consignment note), for chasing a late truck.</summary>
    public string? CarrierReference { get; private set; }

    /// <summary>The supplier's reference for this shipment — their dispatch or packing-list number.</summary>
    public string? SupplierReference { get; private set; }

    public string? Notes { get; private set; }

    public DateTimeOffset? AnnouncedAt { get; private set; }

    /// <summary>The receipt raised from this notice, once there is one.</summary>
    public Guid? GoodsReceiptId { get; private set; }

    public DateTimeOffset? ReceivedAt { get; private set; }

    public DateTimeOffset? CancelledAt { get; private set; }

    private readonly List<AdvanceShippingNoticeLine> _lines = [];

    public IReadOnlyCollection<AdvanceShippingNoticeLine> Lines => _lines.AsReadOnly();

    public decimal TotalAnnouncedQuantity => _lines.Sum(l => l.AnnouncedQuantity);

    private AdvanceShippingNotice()
    {
    }

    public static AdvanceShippingNotice Create(
        Func<Guid, string> numberFactory,
        Guid purchaseOrderId,
        Guid supplierId,
        Guid warehouseId,
        Guid? facilityId,
        DateOnly expectedArrivalDate,
        string? carrierReference = null,
        string? supplierReference = null,
        string? notes = null)
    {
        if (purchaseOrderId == Guid.Empty)
            throw new ArgumentException("Purchase order is required.", nameof(purchaseOrderId));

        if (supplierId == Guid.Empty)
            throw new ArgumentException("Supplier is required.", nameof(supplierId));

        if (warehouseId == Guid.Empty)
            throw new ArgumentException("Warehouse is required.", nameof(warehouseId));

        var asn = new AdvanceShippingNotice
        {
            PurchaseOrderId = purchaseOrderId,
            SupplierId = supplierId,
            WarehouseId = warehouseId,
            FacilityId = facilityId,
            ExpectedArrivalDate = expectedArrivalDate,
            CarrierReference = Clean(carrierReference),
            SupplierReference = Clean(supplierReference),
            Notes = Clean(notes),
        };

        asn.Number = numberFactory(asn.Id);

        if (string.IsNullOrWhiteSpace(asn.Number))
            throw new ArgumentException("ASN number is required.", nameof(numberFactory));

        return asn;
    }

    /// <summary>
    /// Adds a line while the notice is still a draft. The SSCC is validated as a GS1 key: a pallet
    /// label that fails its check digit will never scan at the dock, and finding that out on arrival
    /// is exactly what an advance notice exists to prevent.
    /// </summary>
    public AdvanceShippingNoticeLine AddLine(
        Guid purchaseOrderLineId,
        Guid itemId,
        decimal announcedQuantity,
        string? sscc = null,
        string? lotNumber = null,
        DateOnly? expiryDate = null)
    {
        EnsureDraft("add a line to");

        var line = AdvanceShippingNoticeLine.Create(Id, purchaseOrderLineId, itemId, announcedQuantity, sscc, lotNumber, expiryDate);
        _lines.Add(line);

        return line;
    }

    public void RemoveLine(Guid lineId)
    {
        EnsureDraft("remove a line from");

        if (_lines.RemoveAll(l => l.Id == lineId) == 0)
            throw new ArgumentException("That line is not on this notice.", nameof(lineId));
    }

    public void UpdateHeader(DateOnly expectedArrivalDate, string? carrierReference, string? supplierReference, string? notes)
    {
        EnsureDraft("edit");

        ExpectedArrivalDate = expectedArrivalDate;
        CarrierReference = Clean(carrierReference);
        SupplierReference = Clean(supplierReference);
        Notes = Clean(notes);
    }

    /// <summary>
    /// Commits the notice. Whether each line fits the purchase order — item on the order, quantity
    /// within what is still outstanding — is checked by the handler, which has the order; this
    /// enforces what the aggregate can know on its own.
    /// </summary>
    public void Announce(DateTimeOffset announcedAt)
    {
        EnsureDraft("announce");

        if (_lines.Count == 0)
            throw new InvalidOperationException("A shipping notice needs at least one line before it can be announced.");

        Status = AdvanceShippingNoticeStatus.Announced;
        AnnouncedAt = announcedAt;

        AddDomainEvent(new AdvanceShippingNoticeAnnouncedDomainEvent(
            Id, Number, PurchaseOrderId, SupplierId, WarehouseId, ExpectedArrivalDate, _lines.Count, TotalAnnouncedQuantity));
    }

    /// <summary>Records that a goods receipt was raised from this notice. Only an announced notice can arrive.</summary>
    public void MarkReceived(Guid goodsReceiptId, DateTimeOffset receivedAt)
    {
        if (Status != AdvanceShippingNoticeStatus.Announced)
            throw new InvalidOperationException($"Cannot receive against a shipping notice in {Status} status.");

        if (goodsReceiptId == Guid.Empty)
            throw new ArgumentException("Goods receipt is required.", nameof(goodsReceiptId));

        Status = AdvanceShippingNoticeStatus.Received;
        GoodsReceiptId = goodsReceiptId;
        ReceivedAt = receivedAt;

        AddDomainEvent(new AdvanceShippingNoticeReceivedDomainEvent(Id, Number, PurchaseOrderId, goodsReceiptId));
    }

    /// <summary>
    /// The shipment is not coming. Nothing on the purchase order changes: an announcement never
    /// committed anything there, so there is nothing to release.
    /// </summary>
    public void Cancel(DateTimeOffset cancelledAt)
    {
        if (Status is AdvanceShippingNoticeStatus.Received or AdvanceShippingNoticeStatus.Cancelled)
            throw new InvalidOperationException($"Cannot cancel a shipping notice in {Status} status.");

        Status = AdvanceShippingNoticeStatus.Cancelled;
        CancelledAt = cancelledAt;
    }

    private void EnsureDraft(string verb)
    {
        if (Status != AdvanceShippingNoticeStatus.Draft)
            throw new InvalidOperationException($"Cannot {verb} a shipping notice in {Status} status.");
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

/// <summary>
/// One announced line: a purchase-order line, how much of it is on the way, and — where the supplier
/// labels to GS1 — which pallet or carton it is on and which batch it is.
/// </summary>
public sealed class AdvanceShippingNoticeLine
{
    public Guid Id { get; private set; } = Guid.CreateVersion7();

    public Guid AdvanceShippingNoticeId { get; private set; }

    public Guid PurchaseOrderLineId { get; private set; }

    public Guid ItemId { get; private set; }

    public decimal AnnouncedQuantity { get; private set; }

    /// <summary>
    /// The Serial Shipping Container Code (GS1 AI 00) of the pallet or carton this line travels on.
    /// Eighteen digits, check-digit verified. It is what the dock scans, and it is how a receipt
    /// raised from this notice knows which announced line an arriving pallet belongs to.
    /// </summary>
    public string? Sscc { get; private set; }

    public string? LotNumber { get; private set; }

    public DateOnly? ExpiryDate { get; private set; }

    private AdvanceShippingNoticeLine()
    {
    }

    internal static AdvanceShippingNoticeLine Create(
        Guid advanceShippingNoticeId,
        Guid purchaseOrderLineId,
        Guid itemId,
        decimal announcedQuantity,
        string? sscc,
        string? lotNumber,
        DateOnly? expiryDate)
    {
        if (purchaseOrderLineId == Guid.Empty)
            throw new ArgumentException("Purchase order line is required.", nameof(purchaseOrderLineId));

        if (itemId == Guid.Empty)
            throw new ArgumentException("Item is required.", nameof(itemId));

        if (announcedQuantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(announcedQuantity), "Announced quantity must be positive.");

        var cleanSscc = string.IsNullOrWhiteSpace(sscc) ? null : sscc.Trim();

        if (cleanSscc is not null && (cleanSscc.Length != 18 || !Gs1CheckDigit.IsValid(cleanSscc)))
            throw new ArgumentException("An SSCC is 18 digits ending in a valid GS1 check digit.", nameof(sscc));

        return new AdvanceShippingNoticeLine
        {
            AdvanceShippingNoticeId = advanceShippingNoticeId,
            PurchaseOrderLineId = purchaseOrderLineId,
            ItemId = itemId,
            AnnouncedQuantity = announcedQuantity,
            Sscc = cleanSscc,
            LotNumber = string.IsNullOrWhiteSpace(lotNumber) ? null : lotNumber.Trim(),
            ExpiryDate = expiryDate,
        };
    }
}
