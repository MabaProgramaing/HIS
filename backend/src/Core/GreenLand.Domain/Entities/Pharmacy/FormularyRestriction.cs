using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// One structured condition attached to a <see cref="FormularyEntry"/> (spec §6). Each restriction
/// carries the reference its <see cref="RestrictionType"/> needs, so verification evaluates
/// identifiers rather than parsing a sentence -- the spec forbids clinical rules that hide in free
/// text (spec §7, §17).
/// </summary>
public sealed class FormularyRestriction : AuditableEntity
{
    public Guid FormularyEntryId { get; private set; }

    public FormularyRestrictionType RestrictionType { get; private set; }

    /// <summary>Prescriber specialty ("specialty" catalog) for <see cref="FormularyRestrictionType.Specialty"/>.</summary>
    public Guid? SpecialtyItemId { get; private set; }

    /// <summary>Approved indication (EMR diagnosis definition) for <see cref="FormularyRestrictionType.Indication"/>.</summary>
    public Guid? IndicationDiagnosisId { get; private set; }

    /// <summary>Pharmacy location for <see cref="FormularyRestrictionType.PharmacyLocation"/>, e.g. chemotherapy only in the oncology pharmacy.</summary>
    public Guid? PharmacyLocationId { get; private set; }

    /// <summary>Required prescriber privilege code for <see cref="FormularyRestrictionType.PrescriberPrivilege"/>.</summary>
    public string? RequiredPrivilegeCode { get; private set; }

    /// <summary>Patient type ("patient-type" catalog) for <see cref="FormularyRestrictionType.PatientType"/>.</summary>
    public Guid? PatientTypeItemId { get; private set; }

    public int? MinimumAgeYears { get; private set; }

    public int? MaximumAgeYears { get; private set; }

    /// <summary>Explanatory note shown to the pharmacist alongside the structured condition.</summary>
    public string? Notes { get; private set; }

    public bool IsActive { get; private set; }

    private FormularyRestriction()
    {
    }

    public static FormularyRestriction Create(
        Guid formularyEntryId,
        FormularyRestrictionType restrictionType,
        Guid? specialtyItemId = null,
        Guid? indicationDiagnosisId = null,
        Guid? pharmacyLocationId = null,
        string? requiredPrivilegeCode = null,
        Guid? patientTypeItemId = null,
        int? minimumAgeYears = null,
        int? maximumAgeYears = null,
        string? notes = null)
    {
        // A restriction whose defining reference is missing can never be evaluated, so it would
        // silently pass every check. Reject it here rather than storing an inert safety rule.
        switch (restrictionType)
        {
            case FormularyRestrictionType.Specialty when specialtyItemId is null:
                throw new ArgumentException("A specialty restriction requires a specialty.", nameof(specialtyItemId));
            case FormularyRestrictionType.Indication when indicationDiagnosisId is null:
                throw new ArgumentException("An indication restriction requires a diagnosis.", nameof(indicationDiagnosisId));
            case FormularyRestrictionType.PharmacyLocation when pharmacyLocationId is null:
                throw new ArgumentException("A location restriction requires a pharmacy location.", nameof(pharmacyLocationId));
            case FormularyRestrictionType.PrescriberPrivilege when string.IsNullOrWhiteSpace(requiredPrivilegeCode):
                throw new ArgumentException("A privilege restriction requires a privilege code.", nameof(requiredPrivilegeCode));
            case FormularyRestrictionType.PatientType when patientTypeItemId is null:
                throw new ArgumentException("A patient-type restriction requires a patient type.", nameof(patientTypeItemId));
            case FormularyRestrictionType.AgeRange when minimumAgeYears is null && maximumAgeYears is null:
                throw new ArgumentException("An age restriction requires a minimum or maximum age.", nameof(minimumAgeYears));
            default:
                break;
        }

        if (minimumAgeYears is { } min && maximumAgeYears is { } max && max < min)
            throw new ArgumentException("The maximum age cannot be below the minimum age.", nameof(maximumAgeYears));

        return new FormularyRestriction
        {
            FormularyEntryId = formularyEntryId,
            RestrictionType = restrictionType,
            SpecialtyItemId = specialtyItemId,
            IndicationDiagnosisId = indicationDiagnosisId,
            PharmacyLocationId = pharmacyLocationId,
            RequiredPrivilegeCode = string.IsNullOrWhiteSpace(requiredPrivilegeCode) ? null : requiredPrivilegeCode.Trim().ToUpperInvariant(),
            PatientTypeItemId = patientTypeItemId,
            MinimumAgeYears = minimumAgeYears,
            MaximumAgeYears = maximumAgeYears,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            IsActive = true,
        };
    }

    public void Deactivate() => IsActive = false;
}
