namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// Stewardship tier for an antimicrobial (spec §23). Only <see cref="Restricted"/> and
/// <see cref="ApprovalRequired"/> gate prescribing; the lower tiers exist for reporting and
/// de-escalation review.
/// </summary>
public enum AntimicrobialRestrictionLevel
{
    NotAntimicrobial = 0,
    Unrestricted = 1,
    Monitored = 2,
    Restricted = 3,
    ApprovalRequired = 4,
}
