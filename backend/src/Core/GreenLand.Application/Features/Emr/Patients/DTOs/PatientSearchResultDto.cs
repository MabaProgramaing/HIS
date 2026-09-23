namespace GreenLand.Application.Features.Emr.Patients.DTOs;

/// <summary>
/// A patient search hit. Carries the operational context the search screen needs to route the
/// patient without opening the chart first -- whether they are currently an inpatient and where,
/// and when they were last seen (Master EMR Spec §13).
/// </summary>
public sealed record PatientSearchResultDto(
    Guid Id,
    string Mrn,
    string FirstName,
    string LastName,
    string? MiddleName,
    string? ArabicName,
    DateOnly DateOfBirth,
    string BiologicalSex,
    string? PhoneNumber,
    string? NationalId,
    bool IsActive,
    bool IsDeceased,
    bool IsVip,
    string ConfidentialityLevel,
    bool HasActiveAdmission,
    string? CurrentWardName,
    string? CurrentBedCode,
    DateTimeOffset? LastEncounterAt,
    string? LastEncounterType)
{
    private const string RedactedPlaceholder = "[Redacted -- requires emr:patients:restricted:read]";

    /// <summary>Returns a copy safe to show a caller who lacks
    /// <see cref="PatientDto.RestrictedPermissionCode"/> -- applied after the query already ran, the same
    /// read-time transform <c>GrievanceDto.WithSensitiveFieldsMasked</c> established (HIS-149).
    ///
    /// <para>
    /// <b>The row survives on purpose.</b> Hiding a sensitive patient from search is worse than redacting
    /// one: a patient who cannot be found is looked up another way, and the searcher learns nothing about
    /// why. A redacted row says "this person exists and you may not see their details", and names the
    /// permission that would change that.
    /// </para>
    ///
    /// <para>
    /// <b>What goes and what stays.</b> The name stays, because the searcher typed it -- withholding it
    /// protects nothing and makes the row unusable. What goes is everything the searcher did not already
    /// have: the identifiers (MRN, national ID, phone), the other name spellings, the date of birth, and
    /// above all <b>where the patient currently is</b>. For the case this classification exists for -- a
    /// staff member registered as a patient -- the ward, the bed and the last encounter are the leak, not
    /// the name.
    /// </para>
    ///
    /// <para>
    /// <b>On the fields that cannot say "withheld".</b> <see cref="DateOfBirth"/>, <see cref="BiologicalSex"/>
    /// and <see cref="HasActiveAdmission"/> are not nullable, so they are zeroed rather than blanked. That is
    /// not a claim that the patient was born in year 1 or is not admitted: a row whose
    /// <see cref="ConfidentialityLevel"/> is not <c>Normal</c> and whose <see cref="Mrn"/> is the redaction
    /// placeholder is a redacted row, and every field on it is to be read that way. Making them nullable
    /// would say it more plainly but would change the wire contract for every existing caller.
    /// </para></summary>
    public PatientSearchResultDto WithConfidentialFieldsRedacted() => this with
    {
        Mrn = RedactedPlaceholder,
        MiddleName = MiddleName is null ? null : RedactedPlaceholder,
        ArabicName = ArabicName is null ? null : RedactedPlaceholder,
        NationalId = NationalId is null ? null : RedactedPlaceholder,
        PhoneNumber = PhoneNumber is null ? null : RedactedPlaceholder,
        DateOfBirth = default,
        BiologicalSex = RedactedPlaceholder,
        HasActiveAdmission = false,
        CurrentWardName = null,
        CurrentBedCode = null,
        LastEncounterAt = null,
        LastEncounterType = null,
    };
}
