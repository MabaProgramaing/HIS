namespace GreenLand.Application.Features.Emr.Patients.DTOs;

public sealed record PatientDto(
    Guid Id,
    string Mrn,
    string FirstName,
    string LastName,
    string? MiddleName,
    DateOnly DateOfBirth,
    string BiologicalSex,
    string? Gender,
    string BloodType,
    string? PhoneNumber,
    string? Email,
    string? AddressLine,
    string? City,
    string? NationalId,
    bool IsActive,
    string ConfidentialityLevel,
    DateTimeOffset CreatedAt,
    string? PassportNumber = null,
    string? ExternalIdentifiers = null,
    string? ArabicName = null,
    Guid? MaritalStatusItemId = null,
    string? MaritalStatus = null,
    Guid? NationalityItemId = null,
    string? Nationality = null,
    Guid? PreferredLanguageItemId = null,
    string? PreferredLanguage = null,
    Guid? OccupationItemId = null,
    string? Occupation = null,
    Guid? CityItemId = null,
    string? SecondaryPhoneNumber = null,
    string? Country = null,
    string? EmergencyContactName = null,
    Guid? EmergencyContactRelationItemId = null,
    string? EmergencyContactRelation = null,
    string? EmergencyContactPhone = null,
    string? GuardianName = null,
    Guid? GuardianRelationItemId = null,
    string? GuardianRelation = null,
    string? GuardianPhone = null,
    string? GuardianAuthorizationInfo = null,
    bool IsDeceased = false,
    DateTimeOffset? DeceasedAt = null,
    bool IsVip = false)
{
    /// <summary>Permission required to read a patient classified <c>Sensitive</c> or <c>Restricted</c>
    /// (HIS-149) -- a separate tier from the blanket <c>emr:patients:read</c> the patient queries are
    /// otherwise gated on, the same "own permission tier for a sensitive sub-area" shape
    /// <c>EmployeeDocumentDto.RestrictedPermissionCode</c> and <c>GrievanceDto.RestrictedPermissionCode</c>
    /// already established.
    ///
    /// <para>
    /// <b>The threshold is deliberately lower than HR's.</b> HR gates only at <c>Restricted</c> because its
    /// enum has four levels below it. <see cref="GreenLand.Domain.Entities.Emr.PatientConfidentialityLevel"/>
    /// has three, and the middle one is <b>named</b> <c>Sensitive</c> -- before this it changed which audit
    /// event was written and nothing else, which is the defect HIS-149 exists to fix. So anything that is
    /// not <c>Normal</c> requires this tier.
    /// </para></summary>
    public const string RestrictedPermissionCode = "emr:patients:restricted:read";
}
