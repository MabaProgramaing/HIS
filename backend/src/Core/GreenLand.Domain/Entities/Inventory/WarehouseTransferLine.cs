namespace GreenLand.Domain.Entities.Inventory;

public sealed class WarehouseTransferLine
{
    public Guid Id { get; private set; } = Guid.CreateVersion7();

    public Guid WarehouseTransferId { get; private set; }

    public Guid ItemId { get; private set; }

    public decimal Quantity { get; private set; }

    private WarehouseTransferLine()
    {
    }

    internal static WarehouseTransferLine Create(Guid itemId, decimal quantity)
    {
        if (itemId == Guid.Empty)
            throw new ArgumentException("Item is required.", nameof(itemId));

        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity), "Transfer quantity must be positive.");

        return new WarehouseTransferLine
        {
            ItemId = itemId,
            Quantity = quantity
        };
    }
}
