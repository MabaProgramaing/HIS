namespace GreenLand.Application.Features.Emr.CarePlans.DTOs;

public sealed record CarePlanDto(
    Guid Id,
    Guid PatientId,
    Guid? EncounterId,
    string ProblemDescription,
    string Goal,
    string? Target,
    string Intervention,
    Guid? ResponsiblePersonId,
    string? ResponsibleTeam,
    DateOnly? PlannedDate,
    DateOnly? ReviewDate,
    string? Progress,
    string? Outcome,
    string Status,
    Guid CreatedByUserId);
