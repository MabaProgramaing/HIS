using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Inventory;

/// <summary>How an invoice line reconciles against what was ordered and received (spec §6.10).</summary>
public enum InvoiceMatchStatus
{
    Unmatched = 1,
    Matched = 2,
    VarianceQuantity = 3,
    VariancePrice = 4,
    VarianceBoth = 5,
}

/// <summary>
/// A supplier invoice as inventory sees it (spec §6.10, §25.2). Inventory does not own accounts
/// payable and deliberately stores no ledger posting, approval, or payment state — only the
/// reference and the quantities/amounts needed for the three-way match, so the match can be computed
/// against what was ordered and what was actually accepted.
/// </summary>
public sealed class PurchaseInvoiceReference : AuditableEntity
{
    public Guid PurchaseOrderId { get; private set; }

    /// <summary>The delivery being invoiced. Null for an invoice covering the order rather than one receipt.</summary>
    public Guid? GoodsReceiptId { get; private set; }

    public string SupplierInvoiceNumber { get; private set; } = null!;

    public DateOnly InvoiceDate { get; private set; }

    public decimal InvoicedQuantity { get; private set; }

    public decimal InvoicedAmount { get; private set; }

    public string? Currency { get; private set; }

    /// <summary>
    /// Quantity variance allowed before the match is flagged, as a fraction (0.02 = 2%). Held on the
    /// reference rather than globally because tolerance is a per-supplier, per-contract term.
    /// </summary>
    public decimal QuantityTolerance { get; private set; }

    public decimal PriceTolerance { get; private set; }

    public InvoiceMatchStatus MatchStatus { get; private set; } = InvoiceMatchStatus.Unmatched;

    public string? Notes { get; private set; }

    private PurchaseInvoiceReference()
    {
    }

    public static PurchaseInvoiceReference Create(
        Guid purchaseOrderId,
        string supplierInvoiceNumber,
        DateOnly invoiceDate,
        decimal invoicedQuantity,
        decimal invoicedAmount,
        Guid? goodsReceiptId = null,
        string? currency = null,
        decimal quantityTolerance = 0m,
        decimal priceTolerance = 0m,
        string? notes = null)
    {
        if (purchaseOrderId == Guid.Empty)
            throw new ArgumentException("Purchase order is required.", nameof(purchaseOrderId));

        if (string.IsNullOrWhiteSpace(supplierInvoiceNumber))
            throw new ArgumentException("Supplier invoice number is required.", nameof(supplierInvoiceNumber));

        if (invoicedQuantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(invoicedQuantity), "Invoiced quantity must be positive.");

        if (invoicedAmount < 0)
            throw new ArgumentOutOfRangeException(nameof(invoicedAmount), "Invoiced amount cannot be negative.");

        if (quantityTolerance is < 0 or > 1)
            throw new ArgumentOutOfRangeException(nameof(quantityTolerance), "Tolerance is a fraction between 0 and 1.");

        if (priceTolerance is < 0 or > 1)
            throw new ArgumentOutOfRangeException(nameof(priceTolerance), "Tolerance is a fraction between 0 and 1.");

        return new PurchaseInvoiceReference
        {
            PurchaseOrderId = purchaseOrderId,
            GoodsReceiptId = goodsReceiptId,
            SupplierInvoiceNumber = supplierInvoiceNumber.Trim(),
            InvoiceDate = invoiceDate,
            InvoicedQuantity = invoicedQuantity,
            InvoicedAmount = invoicedAmount,
            Currency = string.IsNullOrWhiteSpace(currency) ? null : currency.Trim().ToUpperInvariant(),
            QuantityTolerance = quantityTolerance,
            PriceTolerance = priceTolerance,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            MatchStatus = InvoiceMatchStatus.Unmatched,
        };
    }

    /// <summary>
    /// Records the outcome of matching this invoice against the accepted quantity and its value. The
    /// comparison is against <em>accepted</em>, not merely received: paying for goods that failed
    /// inspection is exactly what the three-way match exists to catch.
    /// </summary>
    public void ApplyMatch(decimal acceptedQuantity, decimal acceptedValue)
    {
        var quantityVariance = RelativeVariance(InvoicedQuantity, acceptedQuantity);
        var priceVariance = RelativeVariance(InvoicedAmount, acceptedValue);

        var quantityOutOfTolerance = quantityVariance > QuantityTolerance;
        var priceOutOfTolerance = priceVariance > PriceTolerance;

        MatchStatus = (quantityOutOfTolerance, priceOutOfTolerance) switch
        {
            (true, true) => InvoiceMatchStatus.VarianceBoth,
            (true, false) => InvoiceMatchStatus.VarianceQuantity,
            (false, true) => InvoiceMatchStatus.VariancePrice,
            _ => InvoiceMatchStatus.Matched,
        };
    }

    /// <summary>
    /// Variance as a fraction of the expected value. When nothing was expected, any invoiced amount is
    /// a total variance rather than a division by zero — and an invoice of zero against zero matches.
    /// </summary>
    private static decimal RelativeVariance(decimal invoiced, decimal expected)
    {
        if (expected == 0m)
            return invoiced == 0m ? 0m : 1m;

        return Math.Abs(invoiced - expected) / Math.Abs(expected);
    }
}
