using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Inventory;

/// <summary>
/// How much more than was ordered a delivery may contain before it is refused, and how much less
/// before the line can be closed short.
///
/// Over-receipt was an absolute block: <see cref="PurchaseOrderLine.MaxReceivableQuantity"/> is
/// ordered plus bonus, and one unit beyond it threw. That is wrong for the things hospitals actually
/// buy — bulk gauze, saline, anything sold by weight or in supplier pack multiples — where a
/// delivery of 1,002 against an order of 1,000 is normal and refusing it means either turning away
/// stock the hospital has already been invoiced for, or raising a second order to receive two units.
///
/// Under-receipt was the opposite problem: silently allowed, with no threshold at which a line is
/// considered closed, so a short delivery left the order permanently open.
///
/// Scoped like the other inventory policies — item category, supplier, facility, any null for
/// "anything" — and resolved most-specific-first.
/// </summary>
public sealed class ReceiptTolerancePolicy : AuditableEntity
{
    public Guid? ItemCategoryId { get; private set; }

    public Guid? SupplierId { get; private set; }

    public Guid? FacilityId { get; private set; }

    /// <summary>How far above the ordered quantity a receipt may go, as a percentage. Zero is the old behaviour.</summary>
    public decimal OverReceiptPercent { get; private set; }

    /// <summary>
    /// How far below the ordered quantity still counts as complete, as a percentage. A line inside
    /// this is treated as fully received rather than left open for a remainder nobody will deliver.
    /// </summary>
    public decimal UnderReceiptPercent { get; private set; }

    public bool IsActive { get; private set; } = true;

    /// <summary>Most specific wins, weighted as elsewhere: category, then supplier, then facility.</summary>
    public int Specificity =>
        (ItemCategoryId is null ? 0 : 4) + (SupplierId is null ? 0 : 2) + (FacilityId is null ? 0 : 1);

    private ReceiptTolerancePolicy()
    {
    }

    public static ReceiptTolerancePolicy Create(
        decimal overReceiptPercent,
        decimal underReceiptPercent,
        Guid? itemCategoryId = null,
        Guid? supplierId = null,
        Guid? facilityId = null)
    {
        if (overReceiptPercent is < 0 or > 100)
            throw new ArgumentException("Over-receipt tolerance must be between 0 and 100 percent.", nameof(overReceiptPercent));

        if (underReceiptPercent is < 0 or > 100)
            throw new ArgumentException("Under-receipt tolerance must be between 0 and 100 percent.", nameof(underReceiptPercent));

        return new ReceiptTolerancePolicy
        {
            OverReceiptPercent = overReceiptPercent,
            UnderReceiptPercent = underReceiptPercent,
            ItemCategoryId = itemCategoryId,
            SupplierId = supplierId,
            FacilityId = facilityId,
        };
    }

    public bool Matches(Guid? itemCategoryId, Guid? supplierId, Guid? facilityId) =>
        IsActive
        && (ItemCategoryId is null || ItemCategoryId == itemCategoryId)
        && (SupplierId is null || SupplierId == supplierId)
        && (FacilityId is null || FacilityId == facilityId);

    /// <summary>The most that may be received against a line ordered at <paramref name="orderedQuantity"/>.</summary>
    public decimal CeilingFor(decimal orderedQuantity) =>
        Math.Round(orderedQuantity * (1m + (OverReceiptPercent / 100m)), 4);

    /// <summary>At or above this, a line counts as complete even though something is still outstanding.</summary>
    public decimal CompletionThresholdFor(decimal orderedQuantity) =>
        Math.Round(orderedQuantity * (1m - (UnderReceiptPercent / 100m)), 4);

    public void SetActive(bool isActive) => IsActive = isActive;
}
