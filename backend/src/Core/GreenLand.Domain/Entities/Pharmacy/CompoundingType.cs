namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// What kind of preparation a formula produces (spec §33-§36). Drives which pharmacy locations may
/// make it and how strict the release gate is: a sterile or hazardous preparation is not something a
/// non-compounding counter can produce.
/// </summary>
public enum CompoundingType
{
    NonSterile = 1,
    Sterile = 2,
    IvAdmixture = 3,
    Hazardous = 4,
    ParenteralNutrition = 5,
}
