using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Inventory;

/// <summary>
/// One promised delivery instalment for a purchase order line (spec §6.5). A line can be split
/// across several dates; the sum of scheduled quantities is what the supplier committed to, and the
/// earliest outstanding date is what the reliability metric measures a receipt against.
/// </summary>
public sealed class PurchaseOrderDeliverySchedule : AuditableEntity
{
    public Guid PurchaseOrderId { get; private set; }

    public Guid PurchaseOrderLineId { get; private set; }

    public decimal Quantity { get; private set; }

    /// <summary>What the buyer asked for when the order was placed.</summary>
    public DateOnly RequestedDate { get; private set; }

    /// <summary>What the supplier committed to, once they confirm (spec §6.6).</summary>
    public DateOnly? ConfirmedDate { get; private set; }

    public string? Note { get; private set; }

    private PurchaseOrderDeliverySchedule()
    {
    }

    internal static PurchaseOrderDeliverySchedule Create(Guid purchaseOrderLineId, decimal quantity, DateOnly requestedDate, string? note)
    {
        if (purchaseOrderLineId == Guid.Empty)
            throw new ArgumentException("Purchase order line is required.", nameof(purchaseOrderLineId));

        if (quantity <= 0)
            throw new ArgumentException("Scheduled quantity must be positive.", nameof(quantity));

        return new PurchaseOrderDeliverySchedule
        {
            PurchaseOrderLineId = purchaseOrderLineId,
            Quantity = quantity,
            RequestedDate = requestedDate,
            Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim(),
        };
    }

    internal void Confirm(DateOnly confirmedDate) => ConfirmedDate = confirmedDate;

    /// <summary>The date this instalment is actually due: the supplier's commitment if given, else the request.</summary>
    public DateOnly DueDate => ConfirmedDate ?? RequestedDate;
}

/// <summary>
/// A recorded post-approval change to a purchase order (spec §6.5, §34). Approved commercial terms
/// are never silently overwritten — each change is appended as a numbered amendment carrying what
/// changed and why, so the order's history is reconstructable.
/// </summary>
public sealed class PurchaseOrderAmendment : AuditableEntity
{
    public Guid PurchaseOrderId { get; private set; }

    /// <summary>Sequential within the order, starting at 1.</summary>
    public int AmendmentNumber { get; private set; }

    public string ChangeSummary { get; private set; } = null!;

    public string? Reason { get; private set; }

    public Guid? AmendedByUserId { get; private set; }

    public DateTimeOffset AmendedAt { get; private set; }

    private PurchaseOrderAmendment()
    {
    }

    internal static PurchaseOrderAmendment Create(
        int amendmentNumber, string changeSummary, string? reason, Guid? amendedByUserId, DateTimeOffset amendedAt)
    {
        if (string.IsNullOrWhiteSpace(changeSummary))
            throw new ArgumentException("An amendment needs a description of what changed.", nameof(changeSummary));

        return new PurchaseOrderAmendment
        {
            AmendmentNumber = amendmentNumber,
            ChangeSummary = changeSummary.Trim(),
            Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim(),
            AmendedByUserId = amendedByUserId,
            AmendedAt = amendedAt,
        };
    }
}

/// <summary>How a supplier answered one ordered line (spec §6.6).</summary>
public enum SupplierConfirmationLineOutcome
{
    Confirmed = 1,
    PartiallyConfirmed = 2,
    Unavailable = 3,
    SubstituteProposed = 4,
}

/// <summary>
/// A supplier's response to a sent purchase order (spec §6.6). Partial confirmation is normal — a
/// supplier may confirm some lines, reduce others, and propose substitutes — and several
/// confirmations can arrive over time as shipments are scheduled.
/// </summary>
public sealed class SupplierConfirmation : AuditableEntity
{
    public Guid PurchaseOrderId { get; private set; }

    public DateOnly ConfirmationDate { get; private set; }

    public string? SupplierReference { get; private set; }

    public string? Note { get; private set; }

    private readonly List<SupplierConfirmationLine> _lines = [];

    public IReadOnlyCollection<SupplierConfirmationLine> Lines => _lines.AsReadOnly();

    private SupplierConfirmation()
    {
    }

    public static SupplierConfirmation Create(Guid purchaseOrderId, DateOnly confirmationDate, string? supplierReference, string? note)
    {
        if (purchaseOrderId == Guid.Empty)
            throw new ArgumentException("Purchase order is required.", nameof(purchaseOrderId));

        return new SupplierConfirmation
        {
            PurchaseOrderId = purchaseOrderId,
            ConfirmationDate = confirmationDate,
            SupplierReference = string.IsNullOrWhiteSpace(supplierReference) ? null : supplierReference.Trim(),
            Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim(),
        };
    }

    public void AddLine(
        Guid purchaseOrderLineId, SupplierConfirmationLineOutcome outcome, decimal confirmedQuantity,
        DateOnly? expectedDeliveryDate, string? substituteDescription, string? note)
    {
        _lines.Add(SupplierConfirmationLine.Create(
            purchaseOrderLineId, outcome, confirmedQuantity, expectedDeliveryDate, substituteDescription, note));
    }
}

/// <summary>One line of a supplier confirmation (spec §6.6).</summary>
public sealed class SupplierConfirmationLine : AuditableEntity
{
    public Guid SupplierConfirmationId { get; private set; }

    public Guid PurchaseOrderLineId { get; private set; }

    public SupplierConfirmationLineOutcome Outcome { get; private set; }

    public decimal ConfirmedQuantity { get; private set; }

    public DateOnly? ExpectedDeliveryDate { get; private set; }

    public string? SubstituteDescription { get; private set; }

    public string? Note { get; private set; }

    private SupplierConfirmationLine()
    {
    }

    internal static SupplierConfirmationLine Create(
        Guid purchaseOrderLineId, SupplierConfirmationLineOutcome outcome, decimal confirmedQuantity,
        DateOnly? expectedDeliveryDate, string? substituteDescription, string? note)
    {
        if (purchaseOrderLineId == Guid.Empty)
            throw new ArgumentException("Purchase order line is required.", nameof(purchaseOrderLineId));

        if (confirmedQuantity < 0)
            throw new ArgumentException("Confirmed quantity cannot be negative.", nameof(confirmedQuantity));

        if (outcome == SupplierConfirmationLineOutcome.Unavailable && confirmedQuantity != 0)
            throw new ArgumentException("An unavailable line cannot carry a confirmed quantity.", nameof(confirmedQuantity));

        return new SupplierConfirmationLine
        {
            PurchaseOrderLineId = purchaseOrderLineId,
            Outcome = outcome,
            ConfirmedQuantity = confirmedQuantity,
            ExpectedDeliveryDate = expectedDeliveryDate,
            SubstituteDescription = string.IsNullOrWhiteSpace(substituteDescription) ? null : substituteDescription.Trim(),
            Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim(),
        };
    }
}
