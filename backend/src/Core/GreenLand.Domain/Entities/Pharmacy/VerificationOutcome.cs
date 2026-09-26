namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// The pharmacist's clinical decision on an order (spec §16). Strongly typed and owned by Pharmacy --
/// the shared workflow platform routes approvals, it does not decide clinical appropriateness.
/// </summary>
public enum VerificationOutcome
{
    Verified = 1,
    VerifiedWithIntervention = 2,
    ClarificationRequired = 3,
    NotVerified = 4,
    OnHold = 5,
}
