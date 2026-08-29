namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// Where a physical preparation stands (spec §33, §34). Release is a distinct state from "made":
/// a preparation that has not passed its independent check has not been released, and only a
/// released preparation may be dispensed.
/// </summary>
public enum PreparationStatus
{
    InPreparation = 1,
    AwaitingCheck = 2,
    Released = 3,
    Rejected = 4,
    Quarantined = 5,
    Destroyed = 6,
}
