namespace GreenLand.Domain.Entities.Emr;

/// <summary>Care setting the medication belongs to (spec §42's "home"/"inpatient" medications) -- distinct from Status, which is lifecycle state.</summary>
public enum MedicationSource
{
    Inpatient = 1,
    Outpatient = 2,
    Home = 3,
}
