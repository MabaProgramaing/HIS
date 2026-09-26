using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events.Inventory;

/// <summary>
/// A lot is approaching its expiry date (spec §18.2, §36, §42).
///
/// Expiry previously existed only as a report somebody had to remember to open, which is the wrong
/// shape for the problem: stock expires whether or not anyone ran the report that week. This is what
/// lets the information reach a person while there is still time to use, transfer or return the goods.
/// </summary>
public sealed class StockExpiringSoonDomainEvent(
    Guid stockLotId, Guid itemId, string? lotNumber, DateOnly expiryDate, int daysRemaining, decimal quantityAtRisk)
    : IDomainEvent
{
    public Guid StockLotId { get; } = stockLotId;

    public Guid ItemId { get; } = itemId;

    public string? LotNumber { get; } = lotNumber;

    public DateOnly ExpiryDate { get; } = expiryDate;

    /// <summary>Days left, so a consumer can rank what is most urgent without recomputing dates.</summary>
    public int DaysRemaining { get; } = daysRemaining;

    /// <summary>Quantity still on hand from this lot, which is what is actually at stake.</summary>
    public decimal QuantityAtRisk { get; } = quantityAtRisk;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}

/// <summary>
/// A lot has passed its expiry date and must not be issued (spec §18.2, §36). Distinct from the
/// warning: there is nothing left to plan, only stock to quarantine and dispose of.
/// </summary>
public sealed class StockExpiredDomainEvent(
    Guid stockLotId, Guid itemId, string? lotNumber, DateOnly expiryDate, decimal quantityExpired)
    : IDomainEvent
{
    public Guid StockLotId { get; } = stockLotId;

    public Guid ItemId { get; } = itemId;

    public string? LotNumber { get; } = lotNumber;

    public DateOnly ExpiryDate { get; } = expiryDate;

    public decimal QuantityExpired { get; } = quantityExpired;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
