namespace GreenLand.Domain.Entities.Emr;

/// <summary>
/// The stages a surgical case moves through (spec §29). Deliberately linear -- a case cannot jump
/// from booked to completed without passing through theatre and recovery.
/// </summary>
public enum SurgeryCaseStatus
{
    Booked = 1,
    InTheatre = 2,
    InRecovery = 3,
    Completed = 4,
    Cancelled = 5,
}
