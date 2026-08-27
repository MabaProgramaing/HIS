namespace GreenLand.Domain.Entities.Hr;

/// <summary>The workload input dimensions spec §87 lists for workload-based staffing standards.</summary>
public enum WorkloadMetricType
{
    PatientVolume = 1,
    BedOccupancy = 2,
    Admissions = 3,
    ErVisits = 4,
    Surgeries = 5,
    Procedures = 6,
    LabTests = 7,
    ImagingStudies = 8,
    NursingHours = 9,
    PatientAcuity = 10,
    ServiceDemand = 11
}
