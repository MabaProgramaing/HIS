namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// The service model a pharmacy location operates under (spec §1.3, §4). Drives order routing,
/// after-hours rules and which medication classes a location may hold.
/// </summary>
public enum PharmacyServiceType
{
    Central = 1,
    Inpatient = 2,
    Outpatient = 3,
    Emergency = 4,
    OperatingRoom = 5,
    Satellite = 6,
    Oncology = 7,
    IvRoom = 8,
}
