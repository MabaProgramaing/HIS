using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Inventory;

/// <summary>
/// The supplier-item relationship and commercial data (spec §35 SupplierItem, §26.1): a supplier's
/// part number for an item, its purchase pack size and unit, typical lead time, MOQ, and the last
/// recorded price. Unique per (supplier, item). Approved/preferred flags feed RFQ eligibility and PO
/// supplier suggestions (P52, P53).
/// </summary>
public sealed class SupplierItem : AuditableEntity
{
    public Guid SupplierId { get; private set; }

    public Guid ItemId { get; private set; }

    public string? SupplierPartNumber { get; private set; }

    public Guid? PurchaseUomId { get; private set; }

    public decimal? PackSize { get; private set; }

    public int? LeadTimeDays { get; private set; }

    public decimal? MinimumOrderQuantity { get; private set; }

    public decimal? LastPrice { get; private set; }

    public string? Currency { get; private set; }

    public DateOnly? LastPriceEffectiveDate { get; private set; }

    public bool IsApproved { get; private set; }

    public bool IsPreferred { get; private set; }

    private SupplierItem()
    {
    }

    public static SupplierItem Create(
        Guid supplierId,
        Guid itemId,
        string? supplierPartNumber = null,
        Guid? purchaseUomId = null,
        decimal? packSize = null,
        int? leadTimeDays = null,
        decimal? minimumOrderQuantity = null,
        decimal? lastPrice = null,
        string? currency = null,
        DateOnly? lastPriceEffectiveDate = null,
        bool isApproved = true,
        bool isPreferred = false)
    {
        if (supplierId == Guid.Empty)
            throw new ArgumentException("Supplier is required.", nameof(supplierId));

        if (itemId == Guid.Empty)
            throw new ArgumentException("Item is required.", nameof(itemId));

        if (packSize is <= 0)
            throw new ArgumentException("Pack size must be positive.", nameof(packSize));

        if (leadTimeDays is < 0)
            throw new ArgumentException("Lead time cannot be negative.", nameof(leadTimeDays));

        return new SupplierItem
        {
            SupplierId = supplierId,
            ItemId = itemId,
            SupplierPartNumber = string.IsNullOrWhiteSpace(supplierPartNumber) ? null : supplierPartNumber.Trim(),
            PurchaseUomId = purchaseUomId,
            PackSize = packSize,
            LeadTimeDays = leadTimeDays,
            MinimumOrderQuantity = minimumOrderQuantity,
            LastPrice = lastPrice,
            Currency = string.IsNullOrWhiteSpace(currency) ? null : currency.Trim().ToUpperInvariant(),
            LastPriceEffectiveDate = lastPriceEffectiveDate,
            IsApproved = isApproved,
            IsPreferred = isPreferred,
        };
    }

    public void Update(
        string? supplierPartNumber, Guid? purchaseUomId, decimal? packSize, int? leadTimeDays,
        decimal? minimumOrderQuantity, decimal? lastPrice, string? currency, DateOnly? lastPriceEffectiveDate,
        bool isApproved, bool isPreferred)
    {
        if (packSize is <= 0)
            throw new ArgumentException("Pack size must be positive.", nameof(packSize));

        SupplierPartNumber = string.IsNullOrWhiteSpace(supplierPartNumber) ? null : supplierPartNumber.Trim();
        PurchaseUomId = purchaseUomId;
        PackSize = packSize;
        LeadTimeDays = leadTimeDays;
        MinimumOrderQuantity = minimumOrderQuantity;
        LastPrice = lastPrice;
        Currency = string.IsNullOrWhiteSpace(currency) ? null : currency.Trim().ToUpperInvariant();
        LastPriceEffectiveDate = lastPriceEffectiveDate;
        IsApproved = isApproved;
        IsPreferred = isPreferred;
    }

    public void RecordPrice(decimal price, string currency, DateOnly effectiveDate)
    {
        LastPrice = price;
        Currency = currency.Trim().ToUpperInvariant();
        LastPriceEffectiveDate = effectiveDate;
    }
}
