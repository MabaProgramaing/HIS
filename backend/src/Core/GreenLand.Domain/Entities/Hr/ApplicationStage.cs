namespace GreenLand.Domain.Entities.Hr;

/// <summary>Configurable recruitment pipeline stages (spec §13).</summary>
public enum ApplicationStage
{
    Applied = 1,
    Screening = 2,
    Shortlisted = 3,
    HrInterview = 4,
    TechnicalInterview = 5,
    DepartmentInterview = 6,
    ClinicalInterview = 7,
    Assessment = 8,
    CredentialVerification = 9,
    ReferenceCheck = 10,
    BackgroundCheck = 11,
    MedicalExamination = 12,
    OfferPending = 13,
    OfferSent = 14,
    Accepted = 15,
    Rejected = 16,
    Hired = 17
}
