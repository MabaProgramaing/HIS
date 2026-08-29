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

    /// <summary>
    /// Where the count was taken (spec §23.2, "capture physical quantity by item/location/batch/
    /// serial/status"). Null for a count scoped to a whole warehouse rather than to shelves.
    /// </summary>
    public Guid? LocationId { get; private set; }

    /// <summary>The lot counted, for a batch-controlled item.</summary>
    public Guid? StockLotId { get; private set; }

    /// <summary>The serial counted, for a serial-controlled item.</summary>
    public Guid? StockSerialId { get; private set; }

    /// <summary>
    /// Which status bucket this line counts. Counting quarantined stock together with available
    /// stock would produce a variance against the wrong baseline.
    /// </summary>
    public StockStatus StockStatus { get; private set; } = StockStatus.Available;

    /// <summary>
    /// The first count, kept when a line is recounted (spec §23.2, "support recount and discrepancy
    /// investigation"). Preserved rather than overwritten because the difference between the two
    /// counts is the evidence: a recount that agrees confirms a real variance, and one that does not
    /// says the first count was the problem.
    /// </summary>
    public decimal? FirstCountedQuantity { get; private set; }

    /// <summary>Why the line was recounted.</summary>
    public string? RecountReason { get; private set; }

    public bool WasRecounted => FirstCountedQuantity.HasValue;

    public decimal? Variance => CountedQuantity.HasValue ? CountedQuantity.Value - ExpectedQuantity : null;

    private CycleCountLine()
    {
    }

    internal static CycleCountLine Create(
        Guid itemId,
        decimal expectedQuantity,
        Guid? locationId = null,
        Guid? stockLotId = null,
        Guid? stockSerialId = null,
        StockStatus stockStatus = StockStatus.Available)
    {
        if (itemId == Guid.Empty)
            throw new ArgumentException("Item is required.", nameof(itemId));

        if (expectedQuantity < 0)
            throw new ArgumentOutOfRangeException(nameof(expectedQuantity), "Expected quantity cannot be negative.");

        return new CycleCountLine
        {
            ItemId = itemId,
            ExpectedQuantity = expectedQuantity,
            LocationId = locationId,
            StockLotId = stockLotId,
            StockSerialId = stockSerialId,
            StockStatus = stockStatus
        };
    }

    public void RecordCount(decimal countedQuantity)
    {
        if (countedQuantity < 0)
            throw new ArgumentOutOfRangeException(nameof(countedQuantity), "Counted quantity cannot be negative.");

        CountedQuantity = countedQuantity;
    }

    /// <summary>
    /// Counts the line a second time (spec §23.2). The first figure moves to
    /// <see cref="FirstCountedQuantity"/> rather than being lost, because the pair of counts is what
    /// an investigation actually reasons about.
    /// </summary>
    public void Recount(decimal countedQuantity, string reason)
    {
        if (CountedQuantity is null)
            throw new InvalidOperationException("This line has not been counted once yet.");

        if (countedQuantity < 0)
            throw new ArgumentOutOfRangeException(nameof(countedQuantity), "Counted quantity cannot be negative.");

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("A recount must say why it was ordered.", nameof(reason));

        // Only the original first count is preserved. A third count is still investigating the same
        // discrepancy, and the figure worth keeping is the one the counter arrived at unprompted.
        FirstCountedQuantity ??= CountedQuantity;

        CountedQuantity = countedQuantity;
        RecountReason = reason.Trim();
    }

    public void ResetExpectedQuantity(decimal expectedQuantity)
    {
        if (expectedQuantity < 0)
            throw new ArgumentOutOfRangeException(nameof(expectedQuantity), "Expected quantity cannot be negative.");

        ExpectedQuantity = expectedQuantity;
    }
}
