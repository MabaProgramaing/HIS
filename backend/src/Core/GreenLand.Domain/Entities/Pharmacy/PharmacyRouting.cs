using GreenLand.Domain.Common;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// One weekday's opening hours for a pharmacy location (spec §4; HIS-091).
///
/// A single pair of times for the whole week was the shape before this, and it cannot say the thing
/// every hospital actually needs to say: the satellite closes at 16:00 on weekdays and does not open
/// at all on Friday. Rows are per weekday, and a weekday with no row is closed — absence means
/// closed rather than "unknown", because routing has to decide and a maybe is not a decision.
/// </summary>
public sealed class PharmacyLocationHours : AuditableEntity
{
    public Guid PharmacyLocationId { get; private set; }

    public DayOfWeek Day { get; private set; }

    public TimeOnly OpensAt { get; private set; }

    public TimeOnly ClosesAt { get; private set; }

    /// <summary>A shift that runs past midnight, e.g. 22:00 to 06:00.</summary>
    public bool CrossesMidnight => ClosesAt <= OpensAt;

    private PharmacyLocationHours()
    {
    }

    public static PharmacyLocationHours Create(Guid pharmacyLocationId, DayOfWeek day, TimeOnly opensAt, TimeOnly closesAt)
    {
        if (pharmacyLocationId == Guid.Empty)
            throw new ArgumentException("A pharmacy location is required.", nameof(pharmacyLocationId));

        if (opensAt == closesAt)
            throw new ArgumentException("Opening and closing at the same minute is not a day's hours.", nameof(closesAt));

        return new PharmacyLocationHours
        {
            PharmacyLocationId = pharmacyLocationId,
            Day = day,
            OpensAt = opensAt,
            ClosesAt = closesAt,
        };
    }

    /// <summary>Whether this row covers a time of day. A shift that crosses midnight covers both ends.</summary>
    public bool Covers(TimeOnly at) =>
        CrossesMidnight ? at >= OpensAt || at < ClosesAt : at >= OpensAt && at < ClosesAt;

    public void Update(TimeOnly opensAt, TimeOnly closesAt)
    {
        if (opensAt == closesAt)
            throw new ArgumentException("Opening and closing at the same minute is not a day's hours.", nameof(closesAt));

        OpensAt = opensAt;
        ClosesAt = closesAt;
    }
}

/// <summary>
/// The class of medicine a routing rule is about (spec §4; HIS-091). Deliberately the classes a
/// location is already gated on — controlled, hazardous, compounded — rather than a new vocabulary:
/// the rule "send cytotoxics to the theatre satellite" and the flag "this location may prepare
/// cytotoxics" are two halves of the same fact, and a second list would let them disagree.
/// </summary>
public enum RoutedMedicationClass
{
    Any = 0,
    Controlled = 1,
    Hazardous = 2,
    Compounded = 3,
    HighAlert = 4,
    RestrictedAntimicrobial = 5,
}

/// <summary>
/// One ordered routing rule (spec §4, §14; HIS-091).
///
/// Ordered, and first match wins. Rules that all apply at once and are then combined by some scoring
/// function are rules nobody can predict; a pharmacist asked "why did this go to the main pharmacy"
/// should get a rule number and a name back, which is why the outcome stores the reason.
///
/// Every condition is optional and null means "do not care". A rule with no conditions at all is the
/// catch-all a hospital puts last.
/// </summary>
public sealed class RoutingRule : AuditableEntity
{
    /// <summary>Null = enterprise-wide.</summary>
    public Guid? FacilityId { get; private set; }

    /// <summary>Evaluation order; lower first. Ties break on <see cref="AuditableEntity.CreatedAt"/>.</summary>
    public int Sequence { get; private set; }

    public string Name { get; private set; } = null!;

    // ---- Conditions ---------------------------------------------------------------------------

    public EncounterType? EncounterType { get; private set; }

    public OrderPriority? Priority { get; private set; }

    public RoutedMedicationClass MedicationClass { get; private set; }

    /// <summary>The ward the patient is on, for "this ward is served by that satellite".</summary>
    public Guid? WardId { get; private set; }

    // ---- Outcome ------------------------------------------------------------------------------

    public Guid TargetPharmacyLocationId { get; private set; }

    /// <summary>
    /// When true the rule only fires while the target is open, and an out-of-hours order falls
    /// through to the target's after-hours fallback — or, failing that, to the next rule.
    /// </summary>
    public bool RequiresTargetOpen { get; private set; }

    public bool IsActive { get; private set; }

    public string? Notes { get; private set; }

    private RoutingRule()
    {
    }

    public static RoutingRule Create(
        int sequence,
        string name,
        Guid targetPharmacyLocationId,
        Guid? facilityId = null,
        EncounterType? encounterType = null,
        OrderPriority? priority = null,
        RoutedMedicationClass medicationClass = RoutedMedicationClass.Any,
        Guid? wardId = null,
        bool requiresTargetOpen = true,
        string? notes = null)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("A rule needs a name a pharmacist would recognise.", nameof(name));

        if (targetPharmacyLocationId == Guid.Empty)
            throw new ArgumentException("A rule must name the location it routes to.", nameof(targetPharmacyLocationId));

        if (sequence < 0)
            throw new ArgumentOutOfRangeException(nameof(sequence), "A sequence is zero or greater.");

        return new RoutingRule
        {
            Sequence = sequence,
            Name = name.Trim(),
            TargetPharmacyLocationId = targetPharmacyLocationId,
            FacilityId = facilityId,
            EncounterType = encounterType,
            Priority = priority,
            MedicationClass = medicationClass,
            WardId = wardId,
            RequiresTargetOpen = requiresTargetOpen,
            IsActive = true,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
        };
    }

    /// <summary>
    /// Whether this rule's conditions match an order. Hours are not checked here: whether the target
    /// is open is a fact about the location and the clock, not about the order, and the engine
    /// applies it after a match so a fallback can be chosen.
    /// </summary>
    public bool Matches(EncounterType? encounterType, OrderPriority priority, RoutedMedicationClass[] classes, Guid? wardId)
    {
        if (!IsActive)
            return false;

        if (EncounterType is { } required && encounterType != required)
            return false;

        if (Priority is { } requiredPriority && priority != requiredPriority)
            return false;

        if (MedicationClass is not RoutedMedicationClass.Any && !classes.Contains(MedicationClass))
            return false;

        if (WardId is { } ward && wardId != ward)
            return false;

        return true;
    }

    public void Update(
        int sequence,
        string name,
        Guid targetPharmacyLocationId,
        EncounterType? encounterType,
        OrderPriority? priority,
        RoutedMedicationClass medicationClass,
        Guid? wardId,
        bool requiresTargetOpen,
        string? notes)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("A rule needs a name a pharmacist would recognise.", nameof(name));

        if (sequence < 0)
            throw new ArgumentOutOfRangeException(nameof(sequence), "A sequence is zero or greater.");

        Sequence = sequence;
        Name = name.Trim();
        TargetPharmacyLocationId = targetPharmacyLocationId;
        EncounterType = encounterType;
        Priority = priority;
        MedicationClass = medicationClass;
        WardId = wardId;
        RequiresTargetOpen = requiresTargetOpen;
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
    }

    public void Deactivate() => IsActive = false;
}

/// <summary>Which pharmacy action happened outside a location's hours (spec §14; HIS-091).</summary>
public enum AfterHoursAction
{
    Verification = 1,
    Dispense = 2,

    /// <summary>A write to the controlled-drug register.</summary>
    ControlledRegisterWrite = 3,

    Other = 9,
}

/// <summary>
/// An action taken while the pharmacy was closed (spec §14; HIS-091).
///
/// Kept as its own record rather than a flag on each action. Three different entities would each
/// carry an <c>IsAfterHours</c> column that nothing joins, and the question worth answering — "what
/// happened in this building last night, and who was here" — is a question about a night, not about
/// a verification. One table answers it in one query.
/// </summary>
public sealed class AfterHoursEvent : AuditableEntity
{
    public Guid PharmacyLocationId { get; private set; }

    public AfterHoursAction Action { get; private set; }

    public Guid UserId { get; private set; }

    public DateTimeOffset OccurredAt { get; private set; }

    public Guid? PharmacyOrderId { get; private set; }

    public Guid? PatientId { get; private set; }

    /// <summary>Required where the location asks for one; a coded reason, not a note.</summary>
    public Guid? OverrideReasonItemId { get; private set; }

    /// <summary>What the location's hours said at the moment, so the record explains itself later.</summary>
    public string? HoursSummary { get; private set; }

    public string? Notes { get; private set; }

    private AfterHoursEvent()
    {
    }

    public static AfterHoursEvent Record(
        Guid pharmacyLocationId,
        AfterHoursAction action,
        Guid userId,
        DateTimeOffset occurredAt,
        Guid? pharmacyOrderId = null,
        Guid? patientId = null,
        Guid? overrideReasonItemId = null,
        string? hoursSummary = null,
        string? notes = null)
    {
        if (pharmacyLocationId == Guid.Empty)
            throw new ArgumentException("A pharmacy location is required.", nameof(pharmacyLocationId));

        if (userId == Guid.Empty)
            throw new ArgumentException("An acting user is required.", nameof(userId));

        return new AfterHoursEvent
        {
            PharmacyLocationId = pharmacyLocationId,
            Action = action,
            UserId = userId,
            OccurredAt = occurredAt,
            PharmacyOrderId = pharmacyOrderId,
            PatientId = patientId,
            OverrideReasonItemId = overrideReasonItemId,
            HoursSummary = string.IsNullOrWhiteSpace(hoursSummary) ? null : hoursSummary.Trim(),
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
        };
    }
}
