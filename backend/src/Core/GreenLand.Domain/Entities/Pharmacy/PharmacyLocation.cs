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

    /// <summary>
    /// Where an order goes when this location is closed (spec §4, §14; HIS-091). Null means there is
    /// nowhere to fall back to, and routing says so rather than quietly sending the order here
    /// anyway — an order queued at a locked door at 3 a.m. is worse than one nobody routed.
    /// </summary>
    public Guid? AfterHoursFallbackLocationId { get; private set; }

    /// <summary>
    /// Whether working here out of hours takes a coded reason (spec §14; HIS-091). Off by default:
    /// a twenty-four-hour main pharmacy has no out-of-hours, and asking a night pharmacist for a
    /// reason every time they verify would train them to pick the first item in the list.
    /// </summary>
    public bool RequiresAfterHoursOverrideReason { get; private set; }

    /// <summary>
    /// Per-weekday hours (HIS-091). When any row exists these decide whether the location is open and
    /// <see cref="OpensAt"/>/<see cref="ClosesAt"/> are ignored; a weekday with no row is closed.
    /// </summary>
    private readonly List<PharmacyLocationHours> _hours = [];

    public IReadOnlyCollection<PharmacyLocationHours> Hours => _hours;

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

    /// <summary>
    /// Whether the location is staffed at a moment, per weekday (HIS-091). A location with any
    /// weekday row is governed by those rows alone, and a weekday with no row is closed; one with
    /// none falls back to <see cref="IsOpenAt(TimeOnly)"/>, so a location configured before this
    /// existed keeps behaving exactly as it did.
    /// </summary>
    public bool IsOpenAt(DateTimeOffset at)
    {
        if (OperatesAroundTheClock)
            return true;

        if (_hours.Count == 0)
            return IsOpenAt(TimeOnly.FromDateTime(at.DateTime));

        var time = TimeOnly.FromDateTime(at.DateTime);

        if (_hours.Any(h => h.Day == at.DayOfWeek && h.Covers(time)))
            return true;

        // A shift that started yesterday and runs past midnight still covers this morning.
        var yesterday = at.DayOfWeek == DayOfWeek.Sunday ? DayOfWeek.Saturday : at.DayOfWeek - 1;

        return _hours.Any(h => h.Day == yesterday && h.CrossesMidnight && time < h.ClosesAt);
    }

    /// <summary>The week as a person would read it, for the record an after-hours event keeps of itself.</summary>
    public string HoursSummary()
    {
        if (OperatesAroundTheClock)
            return "24/7";

        if (_hours.Count == 0)
        {
            return OpensAt is { } opens && ClosesAt is { } closes
                ? $"{opens:HH\\:mm}-{closes:HH\\:mm} daily"
                : "no hours configured";
        }

        return string.Join(", ", _hours
            .OrderBy(h => (int)h.Day)
            .Select(h => $"{h.Day.ToString()[..3]} {h.OpensAt:HH\\:mm}-{h.ClosesAt:HH\\:mm}"));
    }

    /// <summary>Replaces the week's hours. Passing none makes the location closed on every day.</summary>
    public void SetWeeklyHours(IEnumerable<PharmacyLocationHours> hours)
    {
        _hours.Clear();
        _hours.AddRange(hours);
    }

    /// <summary>Where orders go while this location is closed (HIS-091); null clears it.</summary>
    public void SetAfterHoursFallback(Guid? fallbackLocationId)
    {
        if (fallbackLocationId == Id)
            throw new ArgumentException("A location cannot be its own after-hours fallback.", nameof(fallbackLocationId));

        AfterHoursFallbackLocationId = fallbackLocationId == Guid.Empty ? null : fallbackLocationId;
    }

    public void SetRequiresAfterHoursOverrideReason(bool value) => RequiresAfterHoursOverrideReason = value;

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
