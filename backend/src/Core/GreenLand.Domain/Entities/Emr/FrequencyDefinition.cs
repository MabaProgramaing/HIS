using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Emr;

/// <summary>
/// The dosing semantics of one frequency catalogue item (spec §20; HIS-105).
///
/// <para>
/// Why this is a table of its own rather than fields on <see cref="ClinicalCatalogItem"/>: that
/// entity is the generic row for every clinical coded list in the system — routes, dose units,
/// cancellation reasons, diagnosis certainties, a dozen more. "Administrations per cycle" is
/// meaningless for all of them but one, so putting it there would add columns that are null for
/// every catalogue except this one and invite the next catalogue to add its own. The catalogue stays
/// generic; the meaning hangs off it, one row per item, keyed uniquely so an item cannot have two.
/// </para>
///
/// <para>
/// The shape is <c>AdministrationsPerCycle</c> per <c>CycleHours</c> rather than a plain
/// "times per day", because that is the only way the seeded catalogue fits without a special case:
/// <c>TID</c> is 3 per 24 h, <c>Q8H</c> is 1 per 8 h — arithmetically the same answer, and a
/// pharmacist means different things by them — and <c>WEEKLY</c> is 1 per 168 h, which no
/// times-per-day integer can hold.
/// </para>
/// </summary>
public sealed class FrequencyDefinition : AuditableEntity
{
    public const int HoursPerDay = 24;

    /// <summary>The frequency catalogue item this gives meaning to. Unique: one definition per item.</summary>
    public Guid ClinicalCatalogItemId { get; private set; }

    /// <summary>How many administrations the pattern calls for in one cycle.</summary>
    public int AdministrationsPerCycle { get; private set; }

    /// <summary>How long that cycle is. 24 for a daily pattern, 8 for Q8H, 168 for weekly.</summary>
    public int CycleHours { get; private set; }

    /// <summary>
    /// PRN: taken when needed rather than on a schedule. The day's total is then bounded by
    /// <see cref="MaxAdministrationsPerDay"/> and by nothing else, so a PRN item without that
    /// ceiling has no evaluable per-day figure — which is a gap to report, not a number to invent.
    /// </summary>
    public bool IsAsNeeded { get; private set; }

    /// <summary>The most administrations a day that a PRN order may have. Required to make PRN checkable.</summary>
    public int? MaxAdministrationsPerDay { get; private set; }

    /// <summary>
    /// A cyclic pattern's treatment days, and the gap after them (an oncology-style "7 on, 7 off").
    /// Recorded because §20 asks for it and because a schedule builder needs it; deliberately *not*
    /// folded into <see cref="AdministrationsPerDay"/>, because a per-day dose limit is a statement
    /// about a day on which the medicine is given. Averaging it across the rest days would let a
    /// dose through that is twice the ceiling on every day it is actually taken.
    /// </summary>
    public int? CycleDaysOn { get; private set; }

    public int? CycleDaysOff { get; private set; }

    public ClinicalCatalogItem? CatalogItem { get; private set; }

    /// <summary>
    /// Administrations in a day, as a decimal, or null when the pattern does not bound one. Decimal
    /// because a weekly item is 1/7 of a day's worth and rounding that to an integer would overstate
    /// the day's total sevenfold — which is the wrong direction to be wrong in even when it is the
    /// "safe" one: a limit that fires on every weekly order is a limit nobody reads.
    /// </summary>
    public decimal? AdministrationsPerDay =>
        IsAsNeeded
            ? MaxAdministrationsPerDay
            : CycleHours > 0
                ? Math.Round(AdministrationsPerCycle * (decimal)HoursPerDay / CycleHours, 6)
                : null;

    /// <summary>The hours between administrations on a schedule, or null for PRN.</summary>
    public decimal? IntervalHours =>
        !IsAsNeeded && AdministrationsPerCycle > 0
            ? Math.Round((decimal)CycleHours / AdministrationsPerCycle, 6)
            : null;

    private FrequencyDefinition()
    {
    }

    public static FrequencyDefinition Create(
        Guid clinicalCatalogItemId,
        int administrationsPerCycle,
        int cycleHours,
        bool isAsNeeded = false,
        int? maxAdministrationsPerDay = null,
        int? cycleDaysOn = null,
        int? cycleDaysOff = null)
    {
        if (clinicalCatalogItemId == Guid.Empty)
            throw new ArgumentException("A frequency catalogue item is required.", nameof(clinicalCatalogItemId));

        var definition = new FrequencyDefinition { ClinicalCatalogItemId = clinicalCatalogItemId };

        definition.Apply(administrationsPerCycle, cycleHours, isAsNeeded, maxAdministrationsPerDay, cycleDaysOn, cycleDaysOff);

        return definition;
    }

    public void Update(
        int administrationsPerCycle,
        int cycleHours,
        bool isAsNeeded = false,
        int? maxAdministrationsPerDay = null,
        int? cycleDaysOn = null,
        int? cycleDaysOff = null) =>
        Apply(administrationsPerCycle, cycleHours, isAsNeeded, maxAdministrationsPerDay, cycleDaysOn, cycleDaysOff);

    private void Apply(
        int administrationsPerCycle,
        int cycleHours,
        bool isAsNeeded,
        int? maxAdministrationsPerDay,
        int? cycleDaysOn,
        int? cycleDaysOff)
    {
        if (administrationsPerCycle < 1)
            throw new ArgumentOutOfRangeException(nameof(administrationsPerCycle), "A frequency administers at least once per cycle.");

        if (cycleHours < 1)
            throw new ArgumentOutOfRangeException(nameof(cycleHours), "A cycle is at least an hour long.");

        // 48 a day is the ceiling the dose-calculation validator already uses for a hand-entered
        // figure; a catalogue item that claims more is a data-entry error, not a regimen.
        if (!isAsNeeded && administrationsPerCycle * HoursPerDay > 48 * cycleHours)
            throw new ArgumentOutOfRangeException(nameof(administrationsPerCycle), "More than 48 administrations a day is not a frequency.");

        if (maxAdministrationsPerDay is { } max && (max < 1 || max > 48))
            throw new ArgumentOutOfRangeException(nameof(maxAdministrationsPerDay), "A PRN ceiling is between 1 and 48 a day.");

        if (!isAsNeeded && maxAdministrationsPerDay is not null)
            throw new ArgumentException("A PRN ceiling belongs to an as-needed frequency only.", nameof(maxAdministrationsPerDay));

        if (cycleDaysOn is { } on && on < 1)
            throw new ArgumentOutOfRangeException(nameof(cycleDaysOn), "A cyclic pattern has at least one day on.");

        if (cycleDaysOff is { } off && off < 0)
            throw new ArgumentOutOfRangeException(nameof(cycleDaysOff), "Days off cannot be negative.");

        if (cycleDaysOff is not null && cycleDaysOn is null)
            throw new ArgumentException("Days off describe a cycle that needs its days on.", nameof(cycleDaysOff));

        AdministrationsPerCycle = administrationsPerCycle;
        CycleHours = cycleHours;
        IsAsNeeded = isAsNeeded;
        MaxAdministrationsPerDay = isAsNeeded ? maxAdministrationsPerDay : null;
        CycleDaysOn = cycleDaysOn;
        CycleDaysOff = cycleDaysOff;
    }
}
