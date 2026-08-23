namespace GreenLand.Domain.Entities.Inventory;

public sealed class GoodsReceiptLine
{
    public Guid Id { get; private set; } = Guid.CreateVersion7();

    public Guid GoodsReceiptId { get; private set; }

    public Guid PurchaseOrderLineId { get; private set; }

    public Guid ItemId { get; private set; }

    public decimal Quantity { get; private set; }

    private GoodsReceiptLine()
    {
    }

    internal static GoodsReceiptLine Create(Guid purchaseOrderLineId, Guid itemId, decimal quantity)
    {
        if (purchaseOrderLineId == Guid.Empty)
            throw new ArgumentException("Purchase order line is required.", nameof(purchaseOrderLineId));

        if (itemId == Guid.Empty)
            throw new ArgumentException("Item is required.", nameof(itemId));

        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity), "Received quantity must be positive.");

        return new GoodsReceiptLine
        {
            PurchaseOrderLineId = purchaseOrderLineId,
            ItemId = itemId,
            Quantity = quantity
        };
    }
}
