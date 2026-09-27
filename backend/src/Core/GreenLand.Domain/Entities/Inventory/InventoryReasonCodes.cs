namespace GreenLand.Domain.Entities.Inventory;

/// <summary>
/// Reason codes stamped on ledger rows that other modules need to recognise by value. Kept in one
/// place so the module that writes a code and the module that reacts to it cannot drift apart.
/// </summary>
public static class InventoryReasonCodes
{
    /// <summary>The outbound leg that takes a voided goods receipt's stock back out.</summary>
    public const string GoodsReceiptVoid = "GOODS_RECEIPT_VOID";

    /// <summary>Stock sent back to a supplier.</summary>
    public const string SupplierReturn = "SUPPLIER_RETURN";

    /// <summary>Goods shipped to a customer on a delivery note -- cost of goods sold.</summary>
    public const string SalesDelivery = "SALES_DELIVERY";

    /// <summary>A delivery note voided before it was invoiced: the goods never left, so they come back at what they left at.</summary>
    public const string SalesDeliveryVoid = "SALES_DELIVERY_VOID";

    /// <summary>Goods a customer returned after being invoiced, back on the shelf at what they left at.</summary>
    public const string SalesReturn = "SALES_RETURN";
}
