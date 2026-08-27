namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// Spec §98's workflow, collapsed to the real state-machine gates -- see <see cref="OffboardingCase"/>'s
/// class doc-comment for which of the spec's listed "steps" are gates here versus recorded data instead.
/// </summary>
public enum OffboardingCaseStatus
{
    Initiated = 1,
    ManagerAcknowledged = 2,
    HrReviewed = 3,
    ClearanceInProgress = 4,
    ClearanceComplete = 5,
    FinalSettlementApproved = 6,
    Closed = 7
}
