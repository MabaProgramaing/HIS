namespace GreenLand.Domain.Entities.Emr;

public enum EncounterDispositionType
{
    Home = 1,
    HomeWithHomeHealth = 2,
    AdmittedAsInpatient = 3,
    TransferredToAnotherFacility = 4,
    SkilledNursingFacility = 5,
    AgainstMedicalAdvice = 6,
    LeftWithoutBeingSeen = 7,
    Expired = 8,
    Other = 9,
}
