using GreenLand.Domain.Common;
using GreenLand.Domain.Events.Inventory;

namespace GreenLand.Domain.Entities.Inventory;

/// <summary>Why stock is being held for someone (spec §25).</summary>
public enum ReservationType
{
    Patient = 1,
    Procedure = 2,
    DepartmentRequest = 3,
    PlannedKit = 4,
    EmergencyAllocation = 5,

    /// <summary>Held for a Billing sales order line (spec §126); made and released only by that order.</summary>
    SalesOrder = 6,
}

/// <summary>
/// How binding a reservation is (spec §25.1). A hard reservation moves quantity into the Reserved
/// bucket and it can no longer be issued to anyone else; a soft one records intent for planning
/// without withholding the stock, so an urgent case is never blocked by a provisional booking.
/// </summary>
public enum ReservationStrength
{
    Soft = 1,
    Hard = 2,
}

public enum ReservationStatus
{
    Active = 1,
    Consumed = 2,
    Released = 3,
    Expired = 4,
}

/// <summary>
/// A claim on stock for a patient, procedure, department request, or kit (spec §25). A hard
/// reservation is the mechanism that stops the same units being promised twice: the quantity moves
/// into the Reserved bucket under the item/warehouse advisory lock, so two concurrent reservations
/// of constrained stock cannot both succeed.
///
/// The lot is optional by design (spec §25.2): fixing the batch at reservation time suits a
/// patient-specific implant, while a department request is better served by deferring the choice to
/// picking, where FEFO can pick the batch that should go out first.
/// </summary>
public sealed class StockReservation : AuditableEntity
{
    public string Number { get; private set; } = null!;

    public Guid ItemId { get; private set; }

    public Guid WarehouseId { get; private set; }

    public decimal Quantity { get; private set; }

    /// <summary>Quantity already drawn down by conversion to an issue. Never exceeds <see cref="Quantity"/>.</summary>
    public decimal ConsumedQuantity { get; private set; }

    public ReservationType Type { get; private set; }

    public ReservationStrength Strength { get; private set; }

    /// <summary>
    /// The patient, procedure, or requisition this is held for. Deliberately an opaque reference:
    /// inventory does not own those records and must not depend on their schemas (spec §3.3).
    /// </summary>
    public Guid? SourceReferenceId { get; private set; }

    public string? SourceReferenceType { get; private set; }

    /// <summary>The clinician or department that owns the claim and can release it.</summary>
    public Guid? OwnerUserId { get; private set; }

    public Guid? StockLotId { get; private set; }

    public Guid? LocationId { get; private set; }

    /// <summary>
    /// When the claim lapses. A reservation without an expiry is held until someone acts on it —
    /// appropriate for a scheduled procedure, dangerous as a default for ad-hoc holds, which is why
    /// the command supplies one.
    /// </summary>
    public DateTimeOffset? ExpiresAt { get; private set; }

    public ReservationStatus Status { get; private set; } = ReservationStatus.Active;

    public DateTimeOffset? ClosedAt { get; private set; }

    public string? Notes { get; private set; }

    private StockReservation()
    {
    }

    public static StockReservation Create(
        Func<Guid, string> numberFactory,
        Guid itemId,
        Guid warehouseId,
        decimal quantity,
        ReservationType type,
        ReservationStrength strength,
        Guid? sourceReferenceId = null,
        string? sourceReferenceType = null,
        Guid? ownerUserId = null,
        Guid? stockLotId = null,
        Guid? locationId = null,
        DateTimeOffset? expiresAt = null,
        string? notes = null)
    {
        ArgumentNullException.ThrowIfNull(numberFactory);

        if (itemId == Guid.Empty)
            throw new ArgumentException("Item is required.", nameof(itemId));

        if (warehouseId == Guid.Empty)
            throw new ArgumentException("Warehouse is required.", nameof(warehouseId));

        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity), "Reserved quantity must be positive.");

        var reservation = new StockReservation
        {
            ItemId = itemId,
            WarehouseId = warehouseId,
            Quantity = quantity,
            Type = type,
            Strength = strength,
            SourceReferenceId = sourceReferenceId,
            SourceReferenceType = string.IsNullOrWhiteSpace(sourceReferenceType) ? null : sourceReferenceType.Trim(),
            OwnerUserId = ownerUserId,
            StockLotId = stockLotId,
            LocationId = locationId,
            ExpiresAt = expiresAt,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            Status = ReservationStatus.Active,
        };

        var number = numberFactory(reservation.Id);

        if (string.IsNullOrWhiteSpace(number))
            throw new ArgumentException("Reservation number is required.", nameof(numberFactory));

        reservation.Number = number.Trim();

        reservation.AddDomainEvent(new StockReservedDomainEvent(
            reservation.Id, reservation.Number, itemId, warehouseId, quantity, type.ToString(), strength == ReservationStrength.Hard));

        return reservation;
    }

    /// <summary>Quantity still claimed but not yet drawn down.</summary>
    public decimal RemainingQuantity => Quantity - ConsumedQuantity;

    /// <summary>Only a hard reservation withholds stock; a soft one is a planning marker (spec §25.1).</summary>
    public bool HoldsStock => Strength == ReservationStrength.Hard;

    public bool IsExpired(DateTimeOffset asOf) =>
        Status == ReservationStatus.Active && ExpiresAt is { } expiry && expiry <= asOf;

    /// <summary>
    /// Draws down against the claim as stock is actually issued. Partial consumption is normal — a
    /// procedure may use less than was held — and the reservation closes once nothing remains.
    /// </summary>
    public void Consume(decimal quantity, DateTimeOffset consumedAt)
    {
        if (Status != ReservationStatus.Active)
            throw new InvalidOperationException($"Cannot consume a reservation in {Status} status.");

        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity), "Consumed quantity must be positive.");

        if (quantity > RemainingQuantity)
            throw new InvalidOperationException($"Cannot consume {quantity}; only {RemainingQuantity} remains reserved.");

        ConsumedQuantity += quantity;

        if (RemainingQuantity == 0)
        {
            Status = ReservationStatus.Consumed;
            ClosedAt = consumedAt;
        }
    }

    /// <summary>
    /// Gives up the remaining claim. Returns the quantity that must be released back out of the
    /// Reserved bucket, so the caller posts exactly what was actually being withheld — a partially
    /// consumed reservation releases only its remainder, and a soft one releases nothing.
    /// </summary>
    public decimal Release(DateTimeOffset releasedAt, bool expired = false)
    {
        if (Status != ReservationStatus.Active)
            throw new InvalidOperationException($"Cannot release a reservation in {Status} status.");

        var released = RemainingQuantity;

        Status = expired ? ReservationStatus.Expired : ReservationStatus.Released;
        ClosedAt = releasedAt;

        AddDomainEvent(new ReservationReleasedDomainEvent(Id, Number, ItemId, WarehouseId, released, expired));

        return HoldsStock ? released : 0m;
    }
}
