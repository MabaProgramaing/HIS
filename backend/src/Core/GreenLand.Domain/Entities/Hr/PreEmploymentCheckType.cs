namespace GreenLand.Domain.Entities.Hr;

/// <summary>Mandatory pre-employment requirements (spec §17).</summary>
public enum PreEmploymentCheckType
{
    IdentityVerification = 1,
    BackgroundCheck = 2,
    ReferenceCheck = 3,
    CredentialVerification = 4,
    LicenseVerification = 5,
    MedicalFitness = 6,
    VaccinationRequirement = 7,
    PoliceClearance = 8,
    EducationVerification = 9,
    WorkEligibility = 10,
    VisaWorkPermit = 11
}
