namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// The dimension a formulary restriction constrains (spec §6). Each type reads exactly one of the
/// nullable reference columns on <see cref="FormularyRestriction"/>; the entity's factory enforces
/// that the matching column is supplied so a restriction can never be un-evaluatable.
/// </summary>
public enum FormularyRestrictionType
{
    Specialty = 1,
    Indication = 2,
    PatientType = 3,
    PharmacyLocation = 4,
    PrescriberPrivilege = 5,
    AntimicrobialStewardship = 6,
    ApprovalRequired = 7,
    AgeRange = 8,
}
