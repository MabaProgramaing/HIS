namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// Where the chase for one already-dispensed recalled item stands (spec §39).
///
/// <see cref="NotRetrievable"/> is a deliberate outcome rather than an absence of one: a dose that was
/// already administered cannot come back, and recording that is what lets a recall close honestly.
/// </summary>
public enum RecallFollowUpStatus
{
    Pending = 1,
    Acknowledged = 2,
    PatientContacted = 3,
    Returned = 4,
    Destroyed = 5,
    NotRetrievable = 6,
}

public static class RecallFollowUpStatuses
{
    /// <summary>
    /// The outcomes that close a follow-up. Acknowledging and contacting are progress, not closure --
    /// a recall whose follow-ups are merely acknowledged has not been reconciled.
    /// </summary>
    public static bool IsTerminal(this RecallFollowUpStatus status) =>
        status is RecallFollowUpStatus.Returned
            or RecallFollowUpStatus.Destroyed
            or RecallFollowUpStatus.NotRetrievable;
}


/// <summary>
/// Whether a recall can honestly be closed (spec §39), as pure functions.
///
/// The rule the whole thing turns on: a recall closes when every unit that left the pharmacy is
/// accounted for — returned, destroyed, or documented as unretrievable. Anything else is stock of a
/// recalled lot somewhere in the hospital with a closed recall over it, which is the failure §39 is
/// written against.
/// </summary>
public static class RecallClosureRules
{
    /// <summary>What went out and has not been accounted for.</summary>
    public static decimal Unaccounted(decimal distributed, decimal returned, decimal destroyed, decimal notRetrievable) =>
        Math.Max(0m, distributed - returned - destroyed - notRetrievable);

    /// <summary>
    /// Whether the shelf stock reconciles: what the recall said to block against what pharmacy found
    /// and quarantined. A shortfall is not a reason to refuse closure — the batch may simply have
    /// been issued before the notice arrived — but it is a number the closure note has to explain.
    /// </summary>
    public static decimal QuarantineShortfall(decimal blocked, decimal quarantined) =>
        Math.Max(0m, blocked - quarantined);

    /// <summary>
    /// Closure is refused while a follow-up is open, and while any distributed quantity is
    /// unaccounted for. "Not retrievable" counts as accounted — it is a documented outcome, and the
    /// entity already refuses it without an explanation.
    /// </summary>
    public static bool CanClose(int openFollowUps, decimal unaccounted) =>
        openFollowUps == 0 && unaccounted <= 0m;
}
