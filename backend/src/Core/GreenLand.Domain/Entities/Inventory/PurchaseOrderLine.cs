namespace GreenLand.Domain.Entities.Inventory;

public sealed class PurchaseOrderLine
{
    public Guid Id { get; private set; } = Guid.CreateVersion7();

    public Guid PurchaseOrderId { get; private set; }

    public Guid ItemId { get; private set; }

    public decimal OrderedQuantity { get; private set; }

    public decimal ReceivedQuantity { get; private set; }

    public decimal RemainingQuantity => OrderedQuantity - ReceivedQuantity;

    public bool IsFullyReceived => ReceivedQuantity >= OrderedQuantity;

    private PurchaseOrderLine()
    {
    }

    internal static PurchaseOrderLine Create(Guid itemId, decimal orderedQuantity)
    {
        if (itemId == Guid.Empty)
            throw new ArgumentException("Item is required.", nameof(itemId));

        if (orderedQuantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(orderedQuantity), "Ordered quantity must be positive.");

        return new PurchaseOrderLine
        {
            ItemId = itemId,
            OrderedQuantity = orderedQuantity,
            ReceivedQuantity = 0
        };
    }

    internal void RecordReceipt(decimal quantity)
    {
        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity), "Received quantity must be positive.");

        if (ReceivedQuantity + quantity > OrderedQuantity)
        {
            throw new InvalidOperationException(
                $"Cannot receive {quantity} against a line with only {RemainingQuantity} remaining.");
        }

        ReceivedQuantity += quantity;
    }
}
