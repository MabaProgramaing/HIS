namespace GreenLand.Domain.Entities.Emr;

/// <summary>What an intra-operative anaesthesia timeline entry records (spec §30).</summary>
public enum AnaesthesiaEventType
{
    Induction = 1,
    AirwaySecured = 2,
    MedicationGiven = 3,
    FluidGiven = 4,
    Observation = 5,
    Incident = 6,
    Emergence = 7,
    HandoverToRecovery = 8,
}
