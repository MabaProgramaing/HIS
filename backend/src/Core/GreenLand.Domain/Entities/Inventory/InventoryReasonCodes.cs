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

    /// <summary>Goods shipped to a customer on a sales delivery note -- their cost is the cost of the sale.</summary>
    public const string SalesDelivery = "SALES_DELIVERY";

    /// <summary>Goods a customer returned against a sales invoice, back on the shelf at the cost they shipped at.</summary>
    public const string SalesReturn = "SALES_RETURN";

    /// <summary>A voided delivery's goods, back on the shelf at the cost they shipped at.</summary>
    public const string SalesDeliveryVoid = "SALES_DELIVERY_VOID";
}
