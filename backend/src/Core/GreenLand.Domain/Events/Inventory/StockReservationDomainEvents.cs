using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events.Inventory;

/// <summary>Raised when stock is claimed for a patient, procedure, or request (spec §25, §36).</summary>
public sealed class StockReservedDomainEvent(
    Guid reservationId,
    string number,
    Guid itemId,
    Guid warehouseId,
    decimal quantity,
    string reservationType,
    bool holdsStock) : IDomainEvent
{
    public Guid ReservationId { get; } = reservationId;

    public string Number { get; } = number;

    public Guid ItemId { get; } = itemId;

    public Guid WarehouseId { get; } = warehouseId;

    public decimal Quantity { get; } = quantity;

    public string ReservationType { get; } = reservationType;

    /// <summary>False for a soft reservation, which records intent without withholding the stock.</summary>
    public bool HoldsStock { get; } = holdsStock;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}

/// <summary>
/// Raised when a claim is given up, whether deliberately or by lapsing (spec §25). Expiry is called
/// out separately because a reservation that quietly timed out is a planning signal, not a decision.
/// </summary>
public sealed class ReservationReleasedDomainEvent(
    Guid reservationId,
    string number,
    Guid itemId,
    Guid warehouseId,
    decimal releasedQuantity,
    bool expired) : IDomainEvent
{
    public Guid ReservationId { get; } = reservationId;

    public string Number { get; } = number;

    public Guid ItemId { get; } = itemId;

    public Guid WarehouseId { get; } = warehouseId;

    public decimal ReleasedQuantity { get; } = releasedQuantity;

    public bool Expired { get; } = expired;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
