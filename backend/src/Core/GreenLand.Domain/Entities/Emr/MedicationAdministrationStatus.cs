namespace GreenLand.Domain.Entities.Emr;

public enum MedicationAdministrationStatus
{
    Scheduled = 1,
    Given = 2,
    NotGiven = 3,
    Held = 4,
    Refused = 5,
    Missed = 6,
    Delayed = 7,
}
