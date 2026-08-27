namespace GreenLand.Domain.Entities.Emr;

public enum FindingVerificationStatus
{
    Unconfirmed = 1,
    Provisional = 2,
    Confirmed = 3,
    Refuted = 4,
    EnteredInError = 5,
}
