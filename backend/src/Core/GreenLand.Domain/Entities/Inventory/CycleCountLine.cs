namespace GreenLand.Domain.Entities.Inventory;

public sealed class CycleCountLine
{
    public Guid Id { get; private set; } = Guid.CreateVersion7();

    public Guid CycleCountId { get; private set; }

    public Guid ItemId { get; private set; }

    /// <summary>Snapshot of the ledger's on-hand balance for this item/warehouse at the time the count was created (or last re-snapshotted on Start).</summary>
    public decimal ExpectedQuantity { get; private set; }

    /// <summary>Null until this line is actually counted, while the count is InProgress.</summary>
    public decimal? CountedQuantity { get; private set; }

    public decimal? Variance => CountedQuantity.HasValue ? CountedQuantity.Value - ExpectedQuantity : null;

    private CycleCountLine()
    {
    }

    internal static CycleCountLine Create(Guid itemId, decimal expectedQuantity)
    {
        if (itemId == Guid.Empty)
            throw new ArgumentException("Item is required.", nameof(itemId));

        if (expectedQuantity < 0)
            throw new ArgumentOutOfRangeException(nameof(expectedQuantity), "Expected quantity cannot be negative.");

        return new CycleCountLine
        {
            ItemId = itemId,
            ExpectedQuantity = expectedQuantity
        };
    }

    public void RecordCount(decimal countedQuantity)
    {
        if (countedQuantity < 0)
            throw new ArgumentOutOfRangeException(nameof(countedQuantity), "Counted quantity cannot be negative.");

        CountedQuantity = countedQuantity;
    }

    public void ResetExpectedQuantity(decimal expectedQuantity)
    {
        if (expectedQuantity < 0)
            throw new ArgumentOutOfRangeException(nameof(expectedQuantity), "Expected quantity cannot be negative.");

        ExpectedQuantity = expectedQuantity;
    }
}
