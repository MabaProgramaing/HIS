namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// What a pharmacist flagged during verification (spec §16, §17). A structured category rather than
/// a sentence, so override rates and issue mix are reportable without parsing notes.
/// </summary>
public enum VerificationIssueType
{
    Allergy = 1,
    DrugInteraction = 2,
    DuplicateTherapy = 3,
    DoseOutOfRange = 4,
    RouteMismatch = 5,
    FrequencyConcern = 6,
    RenalAdjustment = 7,
    HepaticAdjustment = 8,
    PediatricDosing = 9,
    PregnancyOrLactation = 10,
    FormularyRestriction = 11,
    NonFormulary = 12,
    ControlledSubstance = 13,
    HighAlertMedication = 14,
    LasaRisk = 15,
    AntimicrobialStewardship = 16,
    MonitoringRequired = 17,
    IncompatibilityOrStability = 18,
    ProductUnavailable = 19,
    Other = 20,
}
