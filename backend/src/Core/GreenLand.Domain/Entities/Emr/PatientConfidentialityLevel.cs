namespace GreenLand.Domain.Entities.Emr;

/// <summary>
/// Patient-level sensitivity classification (spec §85) -- a different grain from
/// ClinicalDocument.DocumentConfidentialityLevel (Phase 15), which classifies one document, not
/// the whole chart (e.g. a staff member registered as a patient).
/// </summary>
public enum PatientConfidentialityLevel
{
    Normal = 1,
    Sensitive = 2,
    Restricted = 3,
}
