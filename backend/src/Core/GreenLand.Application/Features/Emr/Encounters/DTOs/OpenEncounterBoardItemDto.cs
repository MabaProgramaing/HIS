namespace GreenLand.Application.Features.Emr.Encounters.DTOs;

public sealed record OpenEncounterBoardItemDto(
    Guid Id,
    Guid PatientId,
    string PatientFirstName,
    string PatientLastName,
    string Mrn,
    string EncounterType,
    string Reason,
    string Facility,
    DateTimeOffset StartedAt,
    Guid? DepartmentItemId,
    string? DepartmentName,
    Guid? ProviderId);
