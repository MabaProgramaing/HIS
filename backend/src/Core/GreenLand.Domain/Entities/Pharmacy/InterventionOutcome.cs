namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// How the prescriber responded to a pharmacist's recommendation (spec §32). <see cref="Pending"/> is
/// the honest default: an intervention that has not been answered yet is not an accepted one, and the
/// acceptance-rate report depends on that distinction.
/// </summary>
public enum InterventionOutcome
{
    Pending = 1,
    Accepted = 2,
    AcceptedWithModification = 3,
    Rejected = 4,
    NotApplicable = 5,
    Withdrawn = 6,
}
