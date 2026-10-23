namespace GreenLand.Domain.Entities.FacilityLayout;

/// <summary>
/// What a space is used for, as the plan labels it. A fixed list: the 3D map colours by it and the
/// wards are built from the two inpatient kinds, so a hospital-defined value would have nothing to
/// render with. Stored as its name.
/// </summary>
public enum FacilitySpaceType
{
    PatientRoom = 1,
    Isolation = 2,
    NurseStation = 3,
    Clinic = 4,
    Therapy = 5,
    Diagnostic = 6,
    Pharmacy = 7,
    Office = 8,
    StaffArea = 9,
    Waiting = 10,
    Circulation = 11,
    VerticalCirculation = 12,
    Toilet = 13,
    Storage = 14,
    Utility = 15,
    FoodService = 16,
    Prayer = 17,
    Recreation = 18,
    Workshop = 19,
    Outdoor = 20,
}
