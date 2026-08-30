namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// Investigation state of a controlled-drug variance (spec §22). A discrepancy is never deleted:
/// it is resolved, or escalated and then resolved, and the trail stays.
/// </summary>
public enum ControlledDiscrepancyStatus
{
    Open = 1,
    UnderInvestigation = 2,
    Escalated = 3,
    Resolved = 4,
}
