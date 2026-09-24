using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>The AP mirror of <see cref="SalesInvoiceLine"/>. <see cref="ExpenseAccountId"/> is whatever
/// the line debits -- a real expense account normally, or the Goods-Received-Not-Invoiced liability once
/// the invoice is linked to a goods receipt (see <see cref="PurchaseInvoice.LinkToGoodsReceipt"/>).</summary>
public sealed class PurchaseInvoiceLine : AuditableEntity
{
    public Guid PurchaseInvoiceId { get; private set; }

    public int LineNumber { get; private set; }

    public Guid? ItemId { get; private set; }

    public string? Description { get; private set; }

    public decimal Quantity { get; private set; }

    public decimal UnitPrice { get; private set; }

    public InvoiceDiscountType? DiscountType { get; private set; }

    public decimal DiscountValue { get; private set; }

    public decimal DiscountAmount { get; private set; }

    public decimal NetAmount { get; private set; }

    public Guid ExpenseAccountId { get; private set; }

    public Guid? TaxCodeId { get; private set; }

    public Guid? TaxGroupId { get; private set; }

    public decimal TaxAmount { get; private set; }

    public decimal GrossAmount => NetAmount + DiscountAmount;

    public decimal LineTotal => NetAmount + TaxAmount;

    private PurchaseInvoiceLine()
    {
    }

    internal static PurchaseInvoiceLine Create(
        int lineNumber,
        Guid? itemId,
        string? description,
        decimal quantity,
        decimal unitPrice,
        InvoiceDiscountType? discountType,
        decimal discountValue,
        Guid expenseAccountId,
        InvoiceLineTax? tax)
    {
        if (itemId == Guid.Empty)
            throw new ArgumentException("Item cannot be an empty id.", nameof(itemId));

        if (itemId is null && string.IsNullOrWhiteSpace(description))
            throw new ArgumentException("A line without an item needs a description.", nameof(description));

        if (expenseAccountId == Guid.Empty)
            throw new ArgumentException("Expense account is required.", nameof(expenseAccountId));

        var amounts = InvoiceLineAmounts.Compute(quantity, unitPrice, discountType, discountValue, tax);

        return new PurchaseInvoiceLine
        {
            LineNumber = lineNumber,
            ItemId = itemId,
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
            Quantity = quantity,
            UnitPrice = unitPrice,
            DiscountType = discountType,
            DiscountValue = discountValue,
            DiscountAmount = amounts.Discount,
            NetAmount = amounts.Net,
            ExpenseAccountId = expenseAccountId,
            TaxCodeId = tax?.TaxCodeId,
            TaxGroupId = tax?.TaxGroupId,
            TaxAmount = amounts.Tax,
        };
    }

    internal void AssignToInvoice(Guid purchaseInvoiceId) => PurchaseInvoiceId = purchaseInvoiceId;

    internal void RepointExpenseAccount(Guid expenseAccountId) => ExpenseAccountId = expenseAccountId;
}
