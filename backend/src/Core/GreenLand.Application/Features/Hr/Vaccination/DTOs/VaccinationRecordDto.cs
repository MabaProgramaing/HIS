namespace GreenLand.Application.Features.Hr.Vaccination.DTOs;

public sealed record VaccinationRecordDto(
    Guid Id,
    Guid EmployeeId,
    string EmployeeName,
    string EmployeeNumber,
    string VaccineName,
    int DoseNumber,
    DateOnly DateAdministered,
    string? AdministeredBy,
    string? BatchLotNumber,
    string? TiterResult,
    string? ImmunityStatus,
    DateOnly? BoosterDueDate,
    string? Notes,
    DateTimeOffset CreatedAt);
