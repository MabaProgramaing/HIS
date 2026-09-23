using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Inventory;

/// <summary>
/// Consumption-value class (spec §25). A is the small set of items that account for most of the spend
/// and warrant tight control; C is the long tail where the cost of controlling exceeds the value at
/// stake. Computed from actual consumption, never set by hand.
/// </summary>
public enum AbcClass
{
    A = 1,
    B = 2,
    C = 3,
}

/// <summary>
/// Clinical criticality (spec §25). Vital means a stockout can cost a life; Essential, that care is
/// materially degraded; Desirable, that it is an inconvenience.
///
/// This is a clinical judgement, not a calculation — cheap items are routinely vital, and the whole
/// reason VED exists alongside ABC is that spend and criticality are different questions.
/// </summary>
public enum VedClass
{
    Vital = 1,
    Essential = 2,
    Desirable = 3,
}

/// <summary>
/// An item's ABC and VED classification (spec §25).
///
/// The two are kept in one row but assigned by entirely different means, and the distinction is the
/// point of the feature. <b>ABC is computed</b> from consumption value over a period and refreshed by
/// re-running the analysis. <b>VED is set by a person</b> and a recalculation must never touch it — a
/// cheap ampoule of adrenaline is a C item by spend and Vital by consequence, and any system that
/// let the arithmetic overwrite that judgement would eventually let it run out.
///
/// What the combination is <em>for</em>: an AV item (high value, life-critical) deserves tight counting
/// and a real safety buffer; a CD item deserves neither. Treating every item alike wastes effort on the
/// long tail and under-protects the few that matter.
/// </summary>
public sealed class ItemClassification : AuditableEntity
{
    public Guid ItemId { get; private set; }

    /// <summary>Null until an analysis has been run over a period that includes this item.</summary>
    public AbcClass? Abc { get; private set; }

    /// <summary>Null until somebody makes the clinical call. Never inferred.</summary>
    public VedClass? Ved { get; private set; }

    /// <summary>Consumption value over the analysed period, in the analysis currency.</summary>
    public decimal? AnnualConsumptionValue { get; private set; }

    /// <summary>Where this item fell in the cumulative-value curve, as a percentage.</summary>
    public decimal? CumulativeValuePercent { get; private set; }

    public DateTimeOffset? AbcCalculatedAt { get; private set; }

    /// <summary>The window the ABC figures were derived from — without it the number is unreadable.</summary>
    public DateOnly? AbcPeriodStart { get; private set; }

    public DateOnly? AbcPeriodEnd { get; private set; }

    public Guid? VedSetByUserId { get; private set; }

    public DateTimeOffset? VedSetAt { get; private set; }

    /// <summary>Why this item was judged vital/essential/desirable. Genuinely narrative.</summary>
    public string? VedRationale { get; private set; }

    /// <summary>The combined class, e.g. "AV" — what the control policy is actually keyed on.</summary>
    public string? CombinedClass => Abc is null || Ved is null ? null : $"{Abc}{Ved.ToString()![0]}";

    private ItemClassification()
    {
    }

    public static ItemClassification Create(Guid itemId)
    {
        if (itemId == Guid.Empty)
            throw new ArgumentException("Item is required.", nameof(itemId));

        return new ItemClassification { ItemId = itemId };
    }

    /// <summary>
    /// Applies a computed ABC result. Deliberately does not touch VED: the two answer different
    /// questions and an analysis run must never silently reclassify a clinical judgement.
    /// </summary>
    public void ApplyAbc(
        AbcClass abc,
        decimal consumptionValue,
        decimal cumulativeValuePercent,
        DateOnly periodStart,
        DateOnly periodEnd,
        DateTimeOffset calculatedAt)
    {
        if (consumptionValue < 0)
            throw new ArgumentOutOfRangeException(nameof(consumptionValue), "Consumption value cannot be negative.");

        Abc = abc;
        AnnualConsumptionValue = consumptionValue;
        CumulativeValuePercent = cumulativeValuePercent;
        AbcPeriodStart = periodStart;
        AbcPeriodEnd = periodEnd;
        AbcCalculatedAt = calculatedAt;
    }

    /// <summary>Records the clinical criticality call, with who made it and why.</summary>
    public void SetVed(VedClass ved, Guid? setByUserId, DateTimeOffset setAt, string? rationale)
    {
        Ved = ved;
        VedSetByUserId = setByUserId;
        VedSetAt = setAt;
        VedRationale = string.IsNullOrWhiteSpace(rationale) ? null : rationale.Trim();
    }

    /// <summary>
    /// How often stock of this item should be counted, in days (spec §25, §23.2). High-value or
    /// life-critical items are counted often; the long tail annually. Returns null until the item is
    /// classified — guessing a cadence from an unclassified item would be worse than saying nothing.
    /// </summary>
    public int? SuggestedCountIntervalDays => (Abc, Ved) switch
    {
        (null, null) => null,

        // Anything vital is counted monthly regardless of what it costs: the consequence of being
        // wrong is a stockout of something a patient needs, not a variance on a report.
        (_, VedClass.Vital) => 30,

        (AbcClass.A, _) => 30,
        (AbcClass.B, VedClass.Essential) => 60,
        (AbcClass.B, _) => 90,
        (AbcClass.C, VedClass.Essential) => 120,
        (AbcClass.C, _) => 180,

        // VED-only: the ABC arms above already cover every case where ABC is known.
        (null, VedClass.Essential) => 60,
        (null, VedClass.Desirable) => 180,

        // Every declared combination is covered above, but an enum can hold any integer, so a value
        // outside the three -- a stored class from a schema this build does not know -- would otherwise
        // throw out of a property getter, in the middle of whichever list projection touched it.
        // Unrecognised is unclassified, which the contract above already answers with null.
        _ => null,
    };
}
