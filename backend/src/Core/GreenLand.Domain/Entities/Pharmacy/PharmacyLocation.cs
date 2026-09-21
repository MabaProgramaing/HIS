using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// A pharmacy service point (spec §4). Deliberately holds no stock quantity of its own: it points at
/// the Inventory warehouse (and optionally a location within it) that owns the physical ledger, so
/// pharmacy availability is always a read of Inventory rather than a second balance that can diverge
/// (spec §2 "physical stock source of truth", §8).
/// </summary>
public sealed class PharmacyLocation : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public string NameEn { get; private set; } = null!;

    public string? NameAr { get; private set; }

    public PharmacyServiceType ServiceType { get; private set; }

    /// <summary>The Inventory warehouse that owns this location's physical stock (spec §4, §8).</summary>
    public Guid WarehouseId { get; private set; }

    /// <summary>Optional narrowing to a single storage location inside the warehouse.</summary>
    public Guid? WarehouseLocationId { get; private set; }

    /// <summary>
    /// The store this pharmacy requisitions stock from (spec §11; HIS-076) -- normally the main
    /// medical store. Null until someone configures it, and a replenishment request is then told
    /// which store to ask rather than guessing at one.
    /// </summary>
    public Guid? SupplyingWarehouseId { get; private set; }

    public Guid? ResponsiblePharmacistUserId { get; private set; }

    /// <summary>When true <see cref="OpensAt"/>/<see cref="ClosesAt"/> are ignored and after-hours routing never applies.</summary>
    public bool OperatesAroundTheClock { get; private set; }

    public TimeOnly? OpensAt { get; private set; }

    public TimeOnly? ClosesAt { get; private set; }

    /// <summary>Gate for controlled substances (spec §22): only authorized stores may hold or issue them.</summary>
    public bool AllowsControlledDrugs { get; private set; }

    /// <summary>Gate for cytotoxic/hazardous preparation and supply (spec §35).</summary>
    public bool AllowsHazardous { get; private set; }

    public bool AllowsCompounding { get; private set; }

    /// <summary>Lower sorts first when several locations can serve the same order (spec §4).</summary>
    public int FulfillmentPriority { get; private set; }

    public bool IsActive { get; private set; }

    private PharmacyLocation()
    {
    }

    public static PharmacyLocation Create(
        string code,
        string nameEn,
        PharmacyServiceType serviceType,
        Guid warehouseId,
        string? nameAr = null,
        Guid? warehouseLocationId = null,
        Guid? responsiblePharmacistUserId = null,
        bool operatesAroundTheClock = false,
        TimeOnly? opensAt = null,
        TimeOnly? closesAt = null,
        bool allowsControlledDrugs = false,
        bool allowsHazardous = false,
        bool allowsCompounding = false,
        int fulfillmentPriority = 100)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(nameEn))
            throw new ArgumentException("English name is required.", nameof(nameEn));

        if (warehouseId == Guid.Empty)
            throw new ArgumentException("An Inventory warehouse is required -- pharmacy never owns its own stock ledger.", nameof(warehouseId));

        var location = new PharmacyLocation
        {
            Code = code.Trim().ToUpperInvariant(),
            WarehouseId = warehouseId,
            ServiceType = serviceType,
            IsActive = true,
        };

        location.Apply(
            nameEn, nameAr, warehouseLocationId, responsiblePharmacistUserId, operatesAroundTheClock,
            opensAt, closesAt, allowsControlledDrugs, allowsHazardous, allowsCompounding, fulfillmentPriority);

        return location;
    }

    public void Update(
        string nameEn,
        string? nameAr,
        PharmacyServiceType serviceType,
        Guid warehouseId,
        Guid? warehouseLocationId,
        Guid? responsiblePharmacistUserId,
        bool operatesAroundTheClock,
        TimeOnly? opensAt,
        TimeOnly? closesAt,
        bool allowsControlledDrugs,
        bool allowsHazardous,
        bool allowsCompounding,
        int fulfillmentPriority)
    {
        if (warehouseId == Guid.Empty)
            throw new ArgumentException("An Inventory warehouse is required.", nameof(warehouseId));

        ServiceType = serviceType;
        WarehouseId = warehouseId;

        Apply(
            nameEn, nameAr, warehouseLocationId, responsiblePharmacistUserId, operatesAroundTheClock,
            opensAt, closesAt, allowsControlledDrugs, allowsHazardous, allowsCompounding, fulfillmentPriority);
    }

    /// <summary>
    /// The location's own default (spec §8.1 "per-location default"; HIS-074): hold the stock of
    /// every verified order here, whatever its class -- a satellite that dispenses from a small,
    /// contested shelf wants that; a main store usually does not.
    /// </summary>
    public bool ReservesAllVerifiedOrders { get; private set; }

    public void SetReservesAllVerifiedOrders(bool value) => ReservesAllVerifiedOrders = value;

    /// <summary>The store this pharmacy asks for stock (HIS-076); null clears it.</summary>
    public void SetSupplyingWarehouse(Guid? warehouseId)
    {
        if (warehouseId == WarehouseId)
            throw new ArgumentException("A pharmacy cannot requisition stock from its own store.", nameof(warehouseId));

        SupplyingWarehouseId = warehouseId == Guid.Empty ? null : warehouseId;
    }

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;

    /// <summary>
    /// Whether the location is staffed at <paramref name="atTime"/>. A window whose end is before its
    /// start is read as spanning midnight (e.g. 22:00-06:00) rather than as an empty window.
    /// </summary>
    public bool IsOpenAt(TimeOnly atTime)
    {
        if (OperatesAroundTheClock)
            return true;

        if (OpensAt is not { } opens || ClosesAt is not { } closes)
            return false;

        return opens <= closes
            ? atTime >= opens && atTime <= closes
            : atTime >= opens || atTime <= closes;
    }

    private void Apply(
        string nameEn, string? nameAr, Guid? warehouseLocationId, Guid? responsiblePharmacistUserId,
        bool operatesAroundTheClock, TimeOnly? opensAt, TimeOnly? closesAt,
        bool allowsControlledDrugs, bool allowsHazardous, bool allowsCompounding, int fulfillmentPriority)
    {
        if (string.IsNullOrWhiteSpace(nameEn))
            throw new ArgumentException("English name is required.", nameof(nameEn));

        if (!operatesAroundTheClock && (opensAt is null) != (closesAt is null))
            throw new ArgumentException("Opening and closing times must be supplied together.", nameof(opensAt));

        NameEn = nameEn.Trim();
        NameAr = string.IsNullOrWhiteSpace(nameAr) ? null : nameAr.Trim();
        WarehouseLocationId = warehouseLocationId;
        ResponsiblePharmacistUserId = responsiblePharmacistUserId;
        OperatesAroundTheClock = operatesAroundTheClock;
        OpensAt = operatesAroundTheClock ? null : opensAt;
        ClosesAt = operatesAroundTheClock ? null : closesAt;
        AllowsControlledDrugs = allowsControlledDrugs;
        AllowsHazardous = allowsHazardous;
        AllowsCompounding = allowsCompounding;
        FulfillmentPriority = fulfillmentPriority;
    }
}
