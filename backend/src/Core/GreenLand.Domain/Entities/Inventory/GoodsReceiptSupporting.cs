using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Inventory;

/// <summary>Physical state of the delivered packaging as assessed at the dock (spec §6.7).</summary>
public enum PackageCondition
{
    Intact = 1,
    MinorDamage = 2,
    MajorDamage = 3,
    Wet = 4,
    Opened = 5,
    TemperatureCompromised = 6,
}

/// <summary>What went wrong with a delivery (spec §6.7, §14.2).</summary>
public enum ReceiptDiscrepancyType
{
    ShortQuantity = 1,
    ExcessQuantity = 2,
    DamagedGoods = 3,
    MissingItem = 4,
    WrongItem = 5,
    PackagingIssue = 6,
    TemperatureDeviation = 7,
    ExpiredOrShortDated = 8,
    DocumentationMissing = 9,
}

/// <summary>
/// How a discrepancy was settled (spec §6.7). A discrepancy is never simply deleted — closing one
/// requires naming the outcome, so the supplier-performance record keeps what actually happened.
/// </summary>
public enum ReceiptDiscrepancyResolution
{
    Pending = 1,
    AcceptedAsIs = 2,
    ReturnedToSupplier = 3,
    ReplacementRequested = 4,
    CreditRequested = 5,
    WrittenOff = 6,
    Rejected = 7,
}

/// <summary>
/// A recorded difference between what the paperwork promised and what physically arrived
/// (spec §6.7, §14.2). Raised at receiving time and carried until someone resolves it, so an
/// under-delivery or a damaged carton cannot quietly disappear once the stock is put away.
/// </summary>
public sealed class ReceiptDiscrepancy : AuditableEntity
{
    public Guid GoodsReceiptId { get; private set; }

    /// <summary>The affected receipt line. Null for a whole-delivery problem (e.g. missing paperwork).</summary>
    public Guid? GoodsReceiptLineId { get; private set; }

    public ReceiptDiscrepancyType Type { get; private set; }

    /// <summary>What the document said should arrive, in the item's base UOM.</summary>
    public decimal? ExpectedQuantity { get; private set; }

    /// <summary>What was actually counted, in the item's base UOM.</summary>
    public decimal? ActualQuantity { get; private set; }

    /// <summary>Portion of the received quantity that arrived unusable.</summary>
    public decimal? DamagedQuantity { get; private set; }

    /// <summary>Recorded temperature at the dock for a cold-chain deviation, in Celsius.</summary>
    public decimal? RecordedTemperatureCelsius { get; private set; }

    public string Description { get; private set; } = null!;

    public ReceiptDiscrepancyResolution Resolution { get; private set; } = ReceiptDiscrepancyResolution.Pending;

    public string? ResolutionNote { get; private set; }

    public Guid? ResolvedByUserId { get; private set; }

    public DateTimeOffset? ResolvedAt { get; private set; }

    private ReceiptDiscrepancy()
    {
    }

    internal static ReceiptDiscrepancy Create(
        Guid? goodsReceiptLineId,
        ReceiptDiscrepancyType type,
        string description,
        decimal? expectedQuantity = null,
        decimal? actualQuantity = null,
        decimal? damagedQuantity = null,
        decimal? recordedTemperatureCelsius = null)
    {
        if (string.IsNullOrWhiteSpace(description))
            throw new ArgumentException("A discrepancy needs a description of the problem.", nameof(description));

        if (expectedQuantity is < 0)
            throw new ArgumentOutOfRangeException(nameof(expectedQuantity), "Expected quantity cannot be negative.");

        if (actualQuantity is < 0)
            throw new ArgumentOutOfRangeException(nameof(actualQuantity), "Actual quantity cannot be negative.");

        if (damagedQuantity is < 0)
            throw new ArgumentOutOfRangeException(nameof(damagedQuantity), "Damaged quantity cannot be negative.");

        return new ReceiptDiscrepancy
        {
            GoodsReceiptLineId = goodsReceiptLineId,
            Type = type,
            Description = description.Trim(),
            ExpectedQuantity = expectedQuantity,
            ActualQuantity = actualQuantity,
            DamagedQuantity = damagedQuantity,
            RecordedTemperatureCelsius = recordedTemperatureCelsius,
            Resolution = ReceiptDiscrepancyResolution.Pending,
        };
    }

    /// <summary>
    /// Settles the discrepancy. <see cref="ReceiptDiscrepancyResolution.Pending"/> is the open state
    /// and cannot be used to close one, and a settled discrepancy is not re-settled — the record of
    /// how it was handled is part of the supplier's performance history.
    /// </summary>
    public void Resolve(ReceiptDiscrepancyResolution resolution, string? note, Guid? resolvedByUserId, DateTimeOffset resolvedAt)
    {
        if (resolution == ReceiptDiscrepancyResolution.Pending)
            throw new ArgumentException("Pending is the unresolved state; choose how the discrepancy was settled.", nameof(resolution));

        if (Resolution != ReceiptDiscrepancyResolution.Pending)
            throw new InvalidOperationException($"This discrepancy was already resolved as {Resolution}.");

        Resolution = resolution;
        ResolutionNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        ResolvedByUserId = resolvedByUserId;
        ResolvedAt = resolvedAt;
    }
}
