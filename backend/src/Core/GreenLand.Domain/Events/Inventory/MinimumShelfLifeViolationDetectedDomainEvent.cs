using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events.Inventory;

/// <summary>
/// Raised when a batch is picked or proposed with less shelf life than policy requires (spec §18.2).
/// Fires whether or not the policy blocks the pick: a site that merely flags short-dated stock still
/// needs to know it is going out, because the pattern is what reveals a store turning over too slowly.
/// </summary>
public sealed class MinimumShelfLifeViolationDetectedDomainEvent(
    Guid itemId,
    Guid warehouseId,
    Guid? stockLotId,
    string? lotNumber,
    DateOnly? expiryDate,
    int remainingShelfLifeDays,
    int requiredShelfLifeDays,
    bool blocked) : IDomainEvent
{
    public Guid ItemId { get; } = itemId;

    public Guid WarehouseId { get; } = warehouseId;

    public Guid? StockLotId { get; } = stockLotId;

    public string? LotNumber { get; } = lotNumber;

    public DateOnly? ExpiryDate { get; } = expiryDate;

    public int RemainingShelfLifeDays { get; } = remainingShelfLifeDays;

    public int RequiredShelfLifeDays { get; } = requiredShelfLifeDays;

    /// <summary>False when policy only flags the shortfall rather than refusing the batch.</summary>
    public bool Blocked { get; } = blocked;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
