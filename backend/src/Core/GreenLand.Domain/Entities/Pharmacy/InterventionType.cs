namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// What a clinical pharmacist intervened about (spec §32). A typed category rather than a sentence,
/// so acceptance rate and intervention mix are reportable without parsing narrative.
/// </summary>
public enum InterventionType
{
    DoseAdjustment = 1,
    RenalAdjustment = 2,
    HepaticAdjustment = 3,
    DrugInteraction = 4,
    Allergy = 5,
    DuplicateTherapy = 6,
    TherapeuticSubstitution = 7,
    FormularyIssue = 8,
    AntimicrobialStewardship = 9,
    RouteOptimization = 10,
    DurationOfTherapy = 11,
    MonitoringRecommendation = 12,
    Adherence = 13,
    MedicationReconciliation = 14,
    IvToOralSwitch = 15,
    Other = 16,
}
