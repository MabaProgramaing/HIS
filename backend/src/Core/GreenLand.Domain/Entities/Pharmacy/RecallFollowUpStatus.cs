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
