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
    DateTimeOffset CreatedAt);
