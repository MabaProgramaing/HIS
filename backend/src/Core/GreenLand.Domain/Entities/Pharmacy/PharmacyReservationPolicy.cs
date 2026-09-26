using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// When a verified order claims its stock before it is dispensed (spec §8.1 "request reservation for
/// patient-specific dispensing where required"; HIS-074). One row per facility or one enterprise
/// default (no facility); the resolver takes the facility's row when it exists, the built-in
/// values when there is none at all. A reservation is a class decision -- controlled, high-alert,
/// high-cost -- or a blanket one; a location can also ask for every verified order to be held
/// (<see cref="PharmacyLocation.ReservesAllVerifiedOrders"/>). The TTL is the sweep's rule: a hold
/// nobody dispensed against in that time goes back to the shelf.
/// </summary>
public sealed class PharmacyReservationPolicy : AuditableEntity
{
    public const int DefaultTtlHours = 24;

    /// <summary>Null = the enterprise default.</summary>
    public Guid? FacilityId { get; private set; }

    public bool ReserveControlled { get; private set; }

    public bool ReserveHighAlert { get; private set; }

    public bool ReserveHighCost { get; private set; }

    /// <summary>A product whose average unit cost (Inventory's) is at or above this counts as high-cost; null disables the class.</summary>
    public decimal? HighCostUnitThreshold { get; private set; }

    /// <summary>Hold every verified order regardless of class.</summary>
    public bool ReserveAllByDefault { get; private set; }

    /// <summary>Hours a hold lives without being dispensed against before the sweep releases it.</summary>
    public int ReservationTtlHours { get; private set; }

    public bool IsActive { get; private set; }

    private PharmacyReservationPolicy()
    {
    }

    public static PharmacyReservationPolicy Create(
        Guid? facilityId, bool reserveControlled, bool reserveHighAlert, bool reserveHighCost, decimal? highCostUnitThreshold,
        bool reserveAllByDefault, int reservationTtlHours)
    {
        var policy = new PharmacyReservationPolicy { FacilityId = facilityId, IsActive = true };
        policy.Update(reserveControlled, reserveHighAlert, reserveHighCost, highCostUnitThreshold, reserveAllByDefault, reservationTtlHours);
        return policy;
    }

    public void Update(
        bool reserveControlled, bool reserveHighAlert, bool reserveHighCost, decimal? highCostUnitThreshold,
        bool reserveAllByDefault, int reservationTtlHours)
    {
        if (reservationTtlHours is < 1 or > 24 * 30)
            throw new ArgumentException("The reservation TTL is between 1 hour and 30 days.", nameof(reservationTtlHours));

        if (highCostUnitThreshold is < 0)
            throw new ArgumentException("The high-cost threshold cannot be negative.", nameof(highCostUnitThreshold));

        if (reserveHighCost && highCostUnitThreshold is null)
            throw new ArgumentException("Reserving high-cost medications needs a unit-cost threshold.", nameof(highCostUnitThreshold));

        ReserveControlled = reserveControlled;
        ReserveHighAlert = reserveHighAlert;
        ReserveHighCost = reserveHighCost;
        HighCostUnitThreshold = highCostUnitThreshold;
        ReserveAllByDefault = reserveAllByDefault;
        ReservationTtlHours = reservationTtlHours;
    }

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;

    /// <summary>What applies when no row exists: hold controlled and high-alert medications for a day; nothing else.</summary>
    public static (bool ReserveControlled, bool ReserveHighAlert, bool ReserveHighCost, decimal? HighCostUnitThreshold, bool ReserveAllByDefault, int TtlHours) BuiltIn =>
        (true, true, false, null, false, DefaultTtlHours);
}
