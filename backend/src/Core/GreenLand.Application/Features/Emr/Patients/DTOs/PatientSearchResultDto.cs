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
    string? LastEncounterType);
