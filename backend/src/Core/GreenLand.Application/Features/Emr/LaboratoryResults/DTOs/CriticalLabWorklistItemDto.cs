namespace GreenLand.Application.Features.Emr.LaboratoryResults.DTOs;

public sealed record CriticalLabWorklistItemDto(
    Guid Id,
    Guid PatientId,
    string PatientFirstName,
    string PatientLastName,
    string Mrn,
    string TestName,
    decimal? NumericResult,
    string? TextResult,
    string? Unit,
    DateTimeOffset? ResultedAt);
