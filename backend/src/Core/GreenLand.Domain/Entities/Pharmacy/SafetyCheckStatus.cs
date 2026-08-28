namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// Where one hazardous-handling checklist item stands (spec §35). "Not applicable" is a real answer
/// and is recorded as one, rather than being left indistinguishable from "not done".
/// </summary>
public enum SafetyCheckStatus
{
    Pending = 1,
    Confirmed = 2,
    NotApplicable = 3,
}
